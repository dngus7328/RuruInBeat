using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TMPro;

public sealed class RuruLocalizationEditModeTests
{
    private static Type Locale => Type.GetType("RuruLocale, Assembly-CSharp",true);
    private static string Translate(string source,int language) =>
        (string)Locale.GetMethod("TranslateFor").Invoke(null,new object[]{source,language});
    private static bool Has(string source)=>(bool)Locale.GetMethod("HasTranslation").Invoke(null,new object[]{source});

    [TestCase(0,"게임 시작")]
    [TestCase(1,"Play")]
    [TestCase(2,"ゲームスタート")]
    [TestCase(99,"게임 시작")]
    public void LanguageValuesResolveAndInvalidValuesFallback(int language,string expected)
    {
        Assert.AreEqual(expected,Translate("게임 시작",language));
        Assert.AreEqual("unknown_song_id",Translate("unknown_song_id",language));
        Assert.AreEqual("PERFECT",Translate("PERFECT",language));
    }

    [Test]
    public void LegacySaveDefaultsToKoreanAndPreservesStoryProgress()
    {
        var type=Type.GetType("SaveManager+SaveData, Assembly-CSharp",true);
        var data=JsonUtility.FromJson("{\"tutorialCompleted\":true,\"judgeOffset\":12}",type);
        Assert.AreEqual(0,type.GetField("interfaceLanguage").GetValue(data));
        Assert.AreEqual(true,type.GetField("tutorialCompleted").GetValue(data));
        Assert.AreEqual(12,type.GetField("judgeOffset").GetValue(data));
        type.GetField("interfaceLanguage").SetValue(data,2);
        var round=JsonUtility.FromJson(JsonUtility.ToJson(data),type);
        Assert.AreEqual(2,type.GetField("interfaceLanguage").GetValue(round));
    }

    [Test]
    public void EveryRegisteredStoryAndTutorialLineHasBothTranslations()
    {
        foreach(string guid in AssetDatabase.FindAssets("t:StoryData",new[]{"Assets/Resources/Stories"}))
        {
            var obj=AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            Assert.NotNull(obj);
            var so=new SerializedObject(obj);
            Check(so.FindProperty("title").stringValue);
            CheckLines(so.FindProperty("lines"));
        }
        var tutorial=new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Resources/TutorialStory.asset"));
        CheckLines(tutorial.FindProperty("opening")); CheckLines(tutorial.FindProperty("closing"));
        Check(tutorial.FindProperty("incompleteClosing").stringValue);
        Check(tutorial.FindProperty("checkpointFailure").stringValue);
        foreach(string name in new[]{"chapterNames","chapterGuides","chapterSuccess","chapterLead"})
        {
            var p=tutorial.FindProperty(name);
            for(int i=0;i<p.arraySize;i++)Check(p.GetArrayElementAtIndex(i).stringValue);
        }
        var result=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeResultFlow, Assembly-CSharp");
        if(result==null)result=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.NotNull(result);
        foreach(string rank in new[]{"SS","S","A","B","C","F"})
        {
            var lines=(string[])result.GetMethod("ReactionLines").Invoke(null,new object[]{rank});
            Assert.AreEqual(10,lines.Length);
            foreach(string line in lines)Check(line);
        }
    }

    private static void CheckLines(SerializedProperty lines)
    {
        for(int i=0;i<lines.arraySize;i++)Check(lines.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue);
    }
    private static void Check(string source)
    {
        if(string.IsNullOrEmpty(source))return;
        Assert.IsTrue(Has(source),source);
        Assert.IsNotEmpty(Translate(source,1),source);
        Assert.IsNotEmpty(Translate(source,2),source);
        Assert.AreEqual(source,Translate(source,0),source);
    }

    [Test]
    public void TranslationTablesHaveUniqueCompleteKeysAndBundledJapaneseGlyphCoverage()
    {
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var japanese=new HashSet<char>();
        foreach(string path in new[]{"Localization/Captions","Localization/Narrative"})
        {
            var asset=Resources.Load<TextAsset>(path);
            Assert.NotNull(asset,path);
            foreach(string raw in asset.text.Split('\n'))
            {
                var line=raw.TrimEnd('\r');
                if(string.IsNullOrWhiteSpace(line)||line.StartsWith("#"))continue;
                var fields=line.Split('\t');
                Assert.AreEqual(3,fields.Length,line);
                Assert.IsTrue(seen.Add(fields[0]),"Duplicate: "+fields[0]);
                Assert.IsNotEmpty(fields[1],fields[0]); Assert.IsNotEmpty(fields[2],fields[0]);
                foreach(char c in fields[2])
                    if(!char.IsWhiteSpace(c)&&c!='\\')japanese.Add(c);
            }
        }
        var source=Resources.Load<Font>("Localization/MPLUS1p-Bold");
        Assert.NotNull(source);
        Assert.NotNull(Resources.Load<TextAsset>("Localization/MPLUS1p-OFL"));
        var font=TMP_FontAsset.CreateFontAsset(source);
        Assert.NotNull(font);
        try
        {
            font.isMultiAtlasTexturesEnabled=true;
            string missing;
            string chars=new string(new List<char>(japanese).ToArray())+"日本語";
            Assert.IsTrue(font.TryAddCharacters(chars,out missing),"Missing Japanese glyphs: "+missing);
        }
        finally{UnityEngine.Object.DestroyImmediate(font);}
    }
}
