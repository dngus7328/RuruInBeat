using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Display only. The source Korean text (or an explicitly registered format)
// is the stable translation key. Gameplay strings, story identity, chart IDs
// and save records are never translated in place.
public static class RuruLocale
{
    private static Dictionary<string,string[]> captions;
    private static readonly Dictionary<TMP_Text,string> bound = new Dictionary<TMP_Text,string>();
    private static TMP_FontAsset japaneseFallback;
    private static bool attemptedJapaneseFont;
    public static event Action LanguageChanged;

    public static SongSelectLanguage Normalize(int raw) =>
        raw >= 0 && raw <= 2 ? (SongSelectLanguage)raw : SongSelectLanguage.Korean;

    public static SongSelectLanguage Current =>
        Normalize(SaveManager.Instance != null && SaveManager.Instance.Data != null
            ? SaveManager.Instance.Data.interfaceLanguage : 0);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        captions=null; bound.Clear(); LanguageChanged=null;
        attemptedJapaneseFont=false; japaneseFallback=null;
        SceneManager.sceneLoaded-=OnSceneLoaded;
        SceneManager.sceneLoaded+=OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene,LoadSceneMode mode)
    {
        var stale=new List<TMP_Text>();
        foreach(var pair in bound) if(pair.Key==null) stale.Add(pair.Key);
        foreach(var label in stale) bound.Remove(label);
    }

    private static string Decode(string s)=>s.Replace("\\n","\n");
    private static void LoadTable(string path)
    {
        var asset=Resources.Load<TextAsset>(path);
        if(asset==null){Debug.LogWarning("[Locale] Missing table "+path);return;}
        foreach(var row in asset.text.Split('\n'))
        {
            var line=row.TrimEnd('\r');
            if(string.IsNullOrWhiteSpace(line)||line.StartsWith("#")) continue;
            var parts=line.Split('\t');
            if(parts.Length!=3||string.IsNullOrEmpty(parts[0])) {Debug.LogWarning("[Locale] Invalid row in "+path);continue;}
            var key=Decode(parts[0]);
            if(captions.ContainsKey(key)){Debug.LogWarning("[Locale] Duplicate key "+key);continue;}
            captions.Add(key,new[]{key,Decode(parts[1]),Decode(parts[2])});
        }
    }

    private static Dictionary<string,string[]> Table
    {
        get
        {
            if(captions!=null)return captions;
            captions=new Dictionary<string,string[]>(StringComparer.Ordinal);
            LoadTable("Localization/Captions");
            LoadTable("Localization/Narrative");
            return captions;
        }
    }

    public static bool HasTranslation(string source)=>!string.IsNullOrEmpty(source)&&Table.ContainsKey(source);
    public static string TranslateFor(string source,int language)
    {
        if(string.IsNullOrEmpty(source))return source??string.Empty;
        if(!Table.TryGetValue(source,out var values))return source;
        var translated=values[(int)Normalize(language)];
        return string.IsNullOrEmpty(translated)?source:translated;
    }

    public static string Translate(string source)=>TranslateFor(source,(int)Current);
    public static string Format(string source,params object[] args)=>
        string.Format(CultureInfo.InvariantCulture,Translate(source),args);

    public static string Speaker(string source)
    {
        if(source=="루루")return Current==SongSelectLanguage.English?"Ruru":Current==SongSelectLanguage.Japanese?"ルル":source;
        if(source=="피노")return Current==SongSelectLanguage.English?"Pino":Current==SongSelectLanguage.Japanese?"ピノ":source;
        return source??string.Empty;
    }

    // Never substitute based on partial matches. In particular this must
    // not process editable search fields, song IDs, or player input.
    public static void Render(TMP_Text label,string source)
    {
        if(label==null)return;
        string value=Translate(source);
        PrepareFont(label.font,value);
        if(label.text!=value)label.text=value;
    }

    public static void Bind(TMP_Text label,string source)
    {
        if(label==null)return;
        if(!Application.isPlaying){label.text=source;return;}
        if(HasTranslation(source))bound[label]=source;
        else bound.Remove(label);
        Render(label,source);
    }

    public static void BindRoot(Transform root)
    {
        if(root==null||!Application.isPlaying)return;
        foreach(var label in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if(label.GetComponentInParent<TMP_InputField>(true)!=null||bound.ContainsKey(label))continue;
            if(HasTranslation(label.text)) Bind(label,label.text);
            else PrepareFont(label.font,label.text);
        }
    }

    public static void SetLanguage(SongSelectLanguage language,bool persist=true)
    {
        var save=SaveManager.Instance;
        if(save==null||save.Data==null)return;
        var previous=Current;
        var next=Normalize((int)language);
        save.Data.interfaceLanguage=(int)next;
        if(persist&&previous!=next)save.SaveNow();
        var stale=new List<TMP_Text>();
        foreach(var pair in bound)
        {
            if(pair.Key==null){stale.Add(pair.Key);continue;}
            // A runtime writer may have replaced this label with a numeric
            // value or another state. Never resurrect the stale caption.
            if(pair.Key.text!=TranslateFor(pair.Value,(int)previous) &&
                pair.Key.text!=pair.Value){stale.Add(pair.Key);continue;}
            Render(pair.Key,pair.Value);
        }
        foreach(var label in stale)bound.Remove(label);
        LanguageChanged?.Invoke();
    }

    // Candidate fallback: prefer an explicitly packaged TMP asset, otherwise
    // use a Japanese typeface that is already installed on the player's OS.
    // No operating-system font files are copied or redistributed.
    public static void PrepareFont(TMP_FontAsset primary,string value)
    {
        if(primary==null)return;
        bool needsJapanese=Current==SongSelectLanguage.Japanese;
        if(!needsJapanese&&!string.IsNullOrEmpty(value))
            foreach(char c in value)if(c>='\u3040'&&c<='\u30ff'){needsJapanese=true;break;}
        if(!needsJapanese)return;
        if(!attemptedJapaneseFont)
        {
            attemptedJapaneseFont=true;
            japaneseFallback=Resources.Load<TMP_FontAsset>("Localization/JapaneseFont");
            if(japaneseFallback==null)
            {
                var names=Font.GetOSInstalledFontNames();
                string[] preferred={"Noto Sans JP","Noto Sans CJK JP","Yu Gothic UI","Yu Gothic","Meiryo","Hiragino Sans","IPA Gothic"};
                foreach(var name in preferred)
                {
                    if(Array.IndexOf(names,name)<0)continue;
                    var osFont=Font.CreateDynamicFontFromOSFont(name,36);
                    if(osFont==null)continue;
                    japaneseFallback=TMP_FontAsset.CreateFontAsset(osFont);
                    if(japaneseFallback!=null){japaneseFallback.isMultiAtlasTexturesEnabled=true;break;}
                }
            }
            if(japaneseFallback==null)Debug.LogWarning("[Locale] Japanese font is unavailable. A redistributable bundled font is required before release.");
        }
        if(japaneseFallback==null||primary==japaneseFallback)return;
        if(primary.fallbackFontAssetTable==null)primary.fallbackFontAssetTable=new List<TMP_FontAsset>();
        if(!primary.fallbackFontAssetTable.Contains(japaneseFallback))primary.fallbackFontAssetTable.Add(japaneseFallback);
    }
}
