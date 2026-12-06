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

    [TestCase(0,"esc를 누르면 돌아갑니다.")]
    [TestCase(1,"Press esc to go back.")]
    [TestCase(2,"escを押すと戻ります。")]
    public void SettingsBackHintPreservesKoreanSentenceStyle(int language,string expected)
    {
        Assert.IsTrue(Has("esc를 누르면 돌아갑니다."));
        Assert.AreEqual(expected,Translate("Esc: 돌아가기",language));
        Assert.AreEqual(expected,Translate("esc를 누르면 돌아갑니다.",language));
    }

    [Test]
    public void AllAuthoredSettingsBackHintsUseTheSameCanonicalCaption()
    {
        string yaml=System.IO.File.ReadAllText("Assets/Scene/TitleScene.unity");
        const string token="m_text: \"esc\\uB97C \\uB204\\uB974\\uBA74 \\uB3CC\\uC544\\uAC11\\uB2C8\\uB2E4.\"";
        Assert.AreEqual(6,System.Text.RegularExpressions.Regex.Matches(yaml,
            System.Text.RegularExpressions.Regex.Escape(token)).Count);
        StringAssert.DoesNotContain("m_text: \"Esc: ",yaml);
    }

    [TestCase("Fleeting Melody")]
    [TestCase("瞬奏 -SHUNSOU-")]
    [TestCase("찰나의 연주")]
    public void JapaneseSongTitleUsesCanonicalJapaneseName(string original)
    {
        var type=Type.GetType("SongSelectLocalization, Assembly-CSharp",true);
        var language=Type.GetType("SongSelectLanguage, Assembly-CSharp",true);
        var method=type.GetMethod("DisplaySongTitle");
        Assert.AreEqual("瞬奏 -SHUNSOU-",method.Invoke(null,new object[]{Enum.ToObject(language,2),original}));
        Assert.AreEqual("Fleeting Melody",method.Invoke(null,new object[]{Enum.ToObject(language,1),original}));
    }

    [Test]
    public void AlphaCreditAndLicenseCaptionsResolveInAllLanguages()
    {
        var type=Type.GetType("CreditsPanelController, Assembly-CSharp",true);
        foreach(string field in new[]{"CreditsSource","InfoSource"})
        {
            var source=(string)type.GetField(field,BindingFlags.NonPublic|BindingFlags.Static).GetRawConstantValue();
            Check(source);
            for(int lang=0;lang<3;lang++)
            {
                string value=Translate(source,lang);
                StringAssert.Contains("Paperlogy",value);
                StringAssert.Contains("M PLUS 1p Bold",value);
                StringAssert.Contains("Pixabay",value);
                if(field=="CreditsSource") { StringAssert.Contains("Suno",value); StringAssert.Contains("ChatGPT",value); }
                else { StringAssert.Contains("SIL Open Font License 1.1",value); StringAssert.Contains("THIRD_PARTY_NOTICES.txt",value); }
            }
        }
    }

    [Test]
    public void RequiredSettingsAndConfirmCaptionsAreLocalized()
    {
        foreach(string source in new[]{"게임 설정","화면 설정","사운드 설정","조작 설정","기타 설정",
            "게임","화면","사운드","조작","기타","언어","콤보 불투명도","취소","네","아니오","미리보기 안 어디든 클릭",
            "정말 게임을 종료하시겠습니까?","모든 설정을 기본값으로 초기화합니다. 하시겠습니까?"})
        {
            Assert.IsTrue(Has(source),source);
            Assert.AreNotEqual(source,Translate(source,1),source);
            Assert.AreNotEqual(source,Translate(source,2),source);
        }
    }

    [Test]
    public void CommonCancelActionKeepsFullCaptionAndSeparateShortcutAtAllLanguages()
    {
        var layout=Type.GetType("RuruDialogueLayout, Assembly-CSharp",true);
        var parent=new GameObject("Prompt",typeof(RectTransform));
        try
        {
            var rect=parent.GetComponent<RectTransform>();
            rect.sizeDelta=new Vector2(1036.8f,496.8f);
            object[] args={rect,"Cancel","취소",.54f,.88f,null,null};
            var button=(Component)layout.GetMethod("Action").Invoke(null,args);
            var caption=(TMP_Text)args[6];
            var cap=button.transform.Find("ShortcutKey") as RectTransform;
            Assert.NotNull(cap);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(TextOverflowModes.Overflow,caption.overflowMode);
            Assert.Greater(caption.rectTransform.rect.width,150f);
            Assert.Less(caption.rectTransform.offsetMax.x,-cap.rect.width);
            for(int lang=0;lang<3;lang++)
            {
                string value=Translate("취소",lang);
                Locale.GetMethod("PrepareFont").Invoke(null,new object[]{caption.font,value});
                caption.enableAutoSizing=false;
                caption.fontSize=18f;
                Assert.LessOrEqual(caption.GetPreferredValues(value).x,caption.rectTransform.rect.width,value);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(parent); }
    }

    [TestCase("ko",0)]
    [TestCase("en",1)]
    [TestCase("ja",2)]
    [TestCase(" JA\n",2)]
    [TestCase("unknown",0)]
    [TestCase("",0)]
    [TestCase(null,0)]
    public void PackageLanguageSelectsOnlyFirstSave(string marker,int expected)
    {
        var manager=Type.GetType("SaveManager, Assembly-CSharp",true);
        var parse=manager.GetMethod("ParseDownloadLanguage");
        Assert.AreEqual(expected,parse.Invoke(null,new object[]{marker}));
        var initial=manager.GetMethod("CreateFirstSave").Invoke(null,new object[]{expected});
        var field=initial.GetType().GetField("interfaceLanguage");
        Assert.AreEqual(expected,field.GetValue(initial));
        field.SetValue(initial,(expected+1)%3);
        var round=JsonUtility.FromJson(JsonUtility.ToJson(initial),initial.GetType());
        Assert.AreEqual((expected+1)%3,field.GetValue(round));
    }

    [Test]
    public void PackageMarkerIsReadBesideTheExecutableDataDirectory()
    {
        var manager=Type.GetType("SaveManager, Assembly-CSharp",true);
        var read=manager.GetMethod("ReadDownloadLanguage");
        string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"RuruLanguage-"+Guid.NewGuid().ToString("N"));
        string data=System.IO.Path.Combine(root,"RuruInBeat_Data");
        System.IO.Directory.CreateDirectory(data);
        try
        {
            Assert.AreEqual(0,read.Invoke(null,new object[]{data}));
            System.IO.File.WriteAllText(System.IO.Path.Combine(root,"RuruInBeat.language"),"en");
            Assert.AreEqual(1,read.Invoke(null,new object[]{data}));
            System.IO.File.WriteAllText(System.IO.Path.Combine(root,"RuruInBeat.language"),"ja");
            Assert.AreEqual(2,read.Invoke(null,new object[]{data}));
        }
        finally{System.IO.Directory.Delete(root,true);}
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
        var required=new HashSet<char>();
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
                // Include the approved Korean source and both translations,
                // including original-language proper names in Japanese credits.
                foreach(string field in fields)
                    foreach(char c in field.Replace("\\n","\n"))
                        if(!char.IsWhiteSpace(c))required.Add(c);
            }
        }
        var source=Resources.Load<Font>("Localization/MPLUS1p-Bold");
        Assert.NotNull(source);
        Assert.NotNull(Resources.Load<TextAsset>("Localization/MPLUS1p-OFL"));
        // Test the actual primary font plus the production Japanese fallback,
        // not the Japanese font in isolation. Use a transient atlas to avoid
        // writing new glyphs into the project's serialized font asset.
        var ui=Type.GetType("RuruConsoleUI, Assembly-CSharp",true);
        var primary=(TMP_FontAsset)ui.GetMethod("Font").Invoke(null,new object[]{false});
        Assert.NotNull(primary);
        Assert.NotNull(primary.sourceFontFile,"Paperlogy source font");
        var font=TMP_FontAsset.CreateFontAsset(primary.sourceFontFile);
        Assert.NotNull(font);
        try
        {
            font.isMultiAtlasTexturesEnabled=true;
            string chars=new string(new List<char>(required).ToArray())+"日本語";
            Locale.GetMethod("PrepareFont").Invoke(null,new object[]{font,chars});
            Assert.IsNotEmpty(font.fallbackFontAssetTable,"Japanese runtime fallback");
            uint[] missing;
            Assert.IsTrue(font.HasCharacters(chars,out missing,true,true),
                "Missing glyphs in combined production fonts: "+string.Join(",",missing??Array.Empty<uint>()));
        }
        finally{UnityEngine.Object.DestroyImmediate(font);}
    }
}
