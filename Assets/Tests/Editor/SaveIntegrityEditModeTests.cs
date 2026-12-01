using System;
using System.IO;
using System.Reflection;
using System.Collections;
using NUnit.Framework;

public sealed class SaveIntegrityEditModeTests
{
    private string directory;
    private string path;
    private Type manager;
    private Type dataType;

    [SetUp]
    public void SetUp()
    {
        directory = Path.Combine(Path.GetTempPath(), "RuruSaveTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, "save.json");
        manager = Type.GetType("SaveManager, Assembly-CSharp");
        Assert.IsNotNull(manager);
        dataType = manager.GetNestedType("SaveData");
        Assert.IsNotNull(dataType);
    }

    [TearDown]
    public void TearDown()
    {
        if (directory != null && Directory.Exists(directory))
            Directory.Delete(directory, true);
    }

    private object Call(string name, params object[] args)
    {
        var method = manager.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(method, name);
        return method.Invoke(null, args);
    }

    private object NewData(int offset)
    {
        var data = Activator.CreateInstance(dataType);
        dataType.GetField("judgeOffset").SetValue(data, offset);
        return data;
    }

    private T Field<T>(object data, string name)
    {
        return (T)dataType.GetField(name).GetValue(data);
    }

    private object Read(out bool recovered)
    {
        object[] args = { path, false };
        object data = Call("ReadSaveWithBackup", args);
        recovered = (bool)args[1];
        return data;
    }

    [Test]
    public void FirstSaveAndReplacementKeepPreviousData()
    {
        Call("WriteSaveFile", path, NewData(11), false);
        Assert.IsTrue(File.Exists(path));
        Assert.IsFalse(File.Exists(path + ".bak"));

        Call("WriteSaveFile", path, NewData(22), false);
        Assert.AreEqual(22, Field<int>(Read(out bool recovered), "judgeOffset"));
        Assert.IsFalse(recovered);
        Assert.AreEqual(11, Field<int>(Call("ReadSaveFile", path + ".bak"), "judgeOffset"));
        Assert.IsEmpty(Directory.GetFiles(directory, "*.tmp"));

        Call("WriteSaveFile", path, NewData(33), false);
        Assert.AreEqual(33, Field<int>(Read(out recovered), "judgeOffset"));
        Assert.AreEqual(22, Field<int>(Call("ReadSaveFile", path + ".bak"), "judgeOffset"));
    }

    [Test]
    public void CorruptPrimaryRecoversBackupWithoutDestroyingEitherSource()
    {
        Call("WriteSaveFile", path, NewData(11), false);
        Call("WriteSaveFile", path, NewData(22), false);
        File.WriteAllText(path, "{broken");

        object data = Read(out bool recovered);
        Assert.IsTrue(recovered);
        Assert.AreEqual(11, Field<int>(data, "judgeOffset"));
        dataType.GetField("judgeOffset").SetValue(data, 44);
        Call("WriteSaveFile", path, data, recovered);

        Assert.AreEqual(44, Field<int>(Read(out recovered), "judgeOffset"));
        Assert.IsFalse(recovered);
        Assert.AreEqual(11, Field<int>(Call("ReadSaveFile", path + ".bak"), "judgeOffset"));
        string[] damaged = Directory.GetFiles(directory, "save.json.corrupt-*");
        Assert.AreEqual(1, damaged.Length);
        Assert.AreEqual("{broken", File.ReadAllText(damaged[0]));
    }

    [Test]
    public void MissingPrimaryRecoversBackupAndIgnoresInterruptedTemporaryWrite()
    {
        Call("WriteSaveFile", path, NewData(11), false);
        Call("WriteSaveFile", path, NewData(22), false);
        File.Delete(path);
        File.WriteAllText(path + ".interrupted.tmp", "{broken");
        object data = Read(out bool recovered);
        Assert.IsTrue(recovered);
        Assert.AreEqual(11, Field<int>(data, "judgeOffset"));
        Call("WriteSaveFile", path, data, recovered);
        Assert.IsTrue(File.Exists(path + ".bak"));
        Assert.AreEqual(11, Field<int>(Read(out recovered), "judgeOffset"));
        Assert.IsFalse(recovered);
    }

    [Test]
    public void LegacySavePreservesProgressAndDefaultsForMissingFields()
    {
        File.WriteAllText(path, "{\"tutorialCompleted\":true,\"completedStoryIds\":[\"opening\"],\"songBestRecords\":[{\"songId\":\"demo\",\"bestScore\":900000,\"bestCombo\":123}]}");
        object data = Read(out bool recovered);
        Assert.IsFalse(recovered);
        Assert.IsTrue(Field<bool>(data, "tutorialCompleted"));
        Assert.AreEqual(5f, Field<float>(data, "noteSpeed"));
        Assert.AreEqual(1f, Field<float>(data, "masterVolume"));
        Assert.AreEqual(120, Field<int>(data, "targetFrameRate"));
        Assert.AreEqual("opening", Field<IList>(data, "completedStoryIds")[0]);
        object record = Field<IList>(data, "songBestRecords")[0];
        Assert.AreEqual(900000, record.GetType().GetField("bestScore").GetValue(record));
        Assert.AreEqual(123, record.GetType().GetField("bestCombo").GetValue(record));
        Call("WriteSaveFile", path, data, recovered);
        Assert.IsTrue(Field<bool>(Read(out recovered), "tutorialCompleted"));
    }
}
