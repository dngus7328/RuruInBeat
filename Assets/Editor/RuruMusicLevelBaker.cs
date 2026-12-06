using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;

// Offline, gated K-weighted integrated level (mono/stereo). The shared target
// is at most -18 LUFS and never needs positive gain; reserve 2 dB sample-peak
// headroom as well. Original files, chart times and import settings are untouched.
public sealed class RuruMusicLevelBaker : IPreprocessBuildWithReport
{
    private const string AssetPath="Assets/Resources/RuruMusicLevels.asset";
    private const string Version="music-level-v1";
    private static bool baking;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.delayCall+=()=>{if(!EditorApplication.isPlayingOrWillChangePlaymode)Bake(false);};
        EditorApplication.playModeStateChanged-=OnPlayMode;
        EditorApplication.playModeStateChanged+=OnPlayMode;
    }

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.ExitingEditMode)Bake(false);
    }

    [MenuItem("Tools/Ruru In Beat/Rebuild Music Loudness")]
    public static void Rebuild()=>Bake(true);

    public int callbackOrder=>10;
    public void OnPreprocessBuild(BuildReport report)=>Bake(false);

    private static List<AudioClip> Collect()
    {
        var clips=new HashSet<AudioClip>();
        foreach(string guid in AssetDatabase.FindAssets("t:MouseModeChartAsset"))
        {
            var chart=AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if(chart!=null&&chart.song!=null)clips.Add(chart.song);
        }
        foreach(string guid in AssetDatabase.FindAssets("t:StoryData"))
        {
            var story=AssetDatabase.LoadAssetAtPath<StoryData>(AssetDatabase.GUIDToAssetPath(guid));
            if(story==null)continue;
            if(story.music!=null)clips.Add(story.music);
            if(story.lines!=null)foreach(var line in story.lines)
                if(line!=null&&line.changeMusic&&line.music!=null)clips.Add(line.music);
        }
        var names=new HashSet<string>(StringComparer.Ordinal){"메인BGM","스토리씬BGM",RuruResultMusicLibrary.SuccessName,RuruResultMusicLibrary.FailureName};
        foreach(string guid in AssetDatabase.FindAssets("t:AudioClip",new[]{"Assets"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            if(!names.Contains(Path.GetFileNameWithoutExtension(path).Normalize()))continue;
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if(clip!=null)clips.Add(clip);
        }
        return clips.OrderBy(clip=>AssetDatabase.GetAssetPath(clip),StringComparer.Ordinal).ToList();
    }

    private static void Bake(bool force)
    {
        if(baking)return;
        baking=true;
        string temp="Assets/__RuruMusicPCM_"+Guid.NewGuid().ToString("N");
        try
        {
            var clips=Collect();
            if(clips.Count==0)return;
            string signature=Version+"|"+string.Join("|",clips.Select(c=>{
                string path=AssetDatabase.GetAssetPath(c);
                return path+":"+AssetDatabase.GetAssetDependencyHash(path).ToString();
            }));
            var asset=AssetDatabase.LoadAssetAtPath<RuruMusicLevels>(AssetPath);
            if(!force&&asset!=null&&asset.signature==signature&&asset.entries!=null&&asset.entries.Length==clips.Count)return;
            var entries=new List<RuruMusicLevels.Entry>();
            double target=-18d;
            bool complete=true;
            foreach(var clip in clips)
            {
                try
                {
                    double level,peak;
                    MeasureOriginal(clip,temp,out level,out peak);
                    if(double.IsNaN(level)||double.IsInfinity(level))throw new InvalidOperationException("silent/invalid integrated level");
                    target=Math.Min(target,level-Math.Max(0d,peak+2d));
                    entries.Add(new RuruMusicLevels.Entry{clip=clip,integratedLevel=(float)level,samplePeakDb=(float)peak});
                }
                catch(Exception ex)
                {
                    complete=false;
                    Debug.LogWarning("[Music levels] "+clip.name+": "+ex.Message);
                }
            }
            if(entries.Count==0)return;
            foreach(var entry in entries)
            {
                entry.gain=RuruMusicMix.Compensation(entry.integratedLevel,target);
                Debug.Log(string.Format("[Music levels] {0}: {1:F1} LUFS, peak {2:F1} dBFS, gain {3:F3}",
                    entry.clip.name,entry.integratedLevel,entry.samplePeakDb,entry.gain));
            }
            if(asset==null)
            {
                if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
                asset=ScriptableObject.CreateInstance<RuruMusicLevels>();
                AssetDatabase.CreateAsset(asset,AssetPath);
            }
            asset.signature=complete?signature:string.Empty;
            asset.targetLevel=(float)target;
            asset.entries=entries.ToArray();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log(string.Format("[Music levels] {0}/{1} clips, shared target {2:F1} LUFS",entries.Count,clips.Count,target));
        }
        catch(Exception ex){Debug.LogWarning("[Music levels] Bake failed: "+ex.Message);}
        finally
        {
            if(AssetDatabase.IsValidFolder(temp))AssetDatabase.DeleteAsset(temp);
            baking=false;
        }
    }

    private static void MeasureOriginal(AudioClip source,string folder,out double level,out double peak)
    {
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
        string path=folder+"/"+Path.GetFileName(AssetDatabase.GetAssetPath(source));
        if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),path))throw new InvalidOperationException("PCM copy failed");
        try
        {
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            var settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings=settings;
            importer.loadInBackground=false;
            foreach(string platform in new[]{"Standalone","Android","iPhone","WebGL"})
                if(importer.ContainsSampleSettingsOverride(platform))importer.ClearSampleSettingOverride(platform);
            importer.SaveAndReimport();
            var pcm=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if(pcm==null)throw new InvalidOperationException("PCM clip missing");
            if(pcm.loadState!=AudioDataLoadState.Loaded)pcm.LoadAudioData();
            if(pcm.loadState!=AudioDataLoadState.Loaded||Mathf.Abs(pcm.length-source.length)>.06f)
                throw new InvalidOperationException("PCM load/length mismatch");
            Measure(pcm,out level,out peak);
        }
        finally{AssetDatabase.DeleteAsset(path);}
    }

    private sealed class Filter
    {
        private readonly double b0,b1,b2,a1,a2;
        private double z1,z2;
        public Filter(double b0,double b1,double b2,double a1,double a2)
        {this.b0=b0;this.b1=b1;this.b2=b2;this.a1=a1;this.a2=a2;}
        public double Step(double x)
        {
            double y=b0*x+z1;
            z1=b1*x-a1*y+z2;
            z2=b2*x-a2*y;
            return y;
        }
    }

    private static Filter Shelf(int rate)
    {
        double k=Math.Tan(Math.PI*1681.974450955533d/rate),q=.7071752369554196d;
        double vh=Math.Pow(10d,3.999843853973347d/20d),vb=Math.Pow(vh,.4996667741545416d);
        double a0=1+k/q+k*k;
        return new Filter((vh+vb*k/q+k*k)/a0,2*(k*k-vh)/a0,(vh-vb*k/q+k*k)/a0,
            2*(k*k-1)/a0,(1-k/q+k*k)/a0);
    }

    private static Filter HighPass(int rate)
    {
        double k=Math.Tan(Math.PI*38.13547087602444d/rate),q=.5003270373238773d;
        double a0=1+k/q+k*k;
        return new Filter(1,-2,1,2*(k*k-1)/a0,(1-k/q+k*k)/a0);
    }

    private static void Measure(AudioClip clip,out double level,out double peakDb)
    {
        int channels=clip.channels,rate=clip.frequency;
        if(channels<1||channels>2||rate<8000)throw new InvalidOperationException("unsupported PCM channel count/sample rate");
        var shelf=new Filter[channels];var high=new Filter[channels];
        for(int c=0;c<channels;c++){shelf[c]=Shelf(rate);high[c]=HighPass(rate);}
        int hop=Math.Max(1,rate/10),framesInHop=0;
        double energy=0d,peak=0d;
        var blocks=new List<double>();var recent=new Queue<double>();
        const int chunk=8192;
        float[] data=new float[chunk*channels];
        for(int offset=0;offset<clip.samples;)
        {
            int count=Math.Min(chunk,clip.samples-offset);
            if(data.Length!=count*channels)data=new float[count*channels];
            if(!clip.GetData(data,offset))throw new InvalidOperationException("PCM read failed");
            for(int i=0;i<count;i++)
            {
                for(int c=0;c<channels;c++)
                {
                    double x=data[i*channels+c];
                    peak=Math.Max(peak,Math.Abs(x));
                    double y=high[c].Step(shelf[c].Step(x));
                    energy+=y*y;
                }
                if(++framesInHop==hop)
                {
                    recent.Enqueue(energy/hop);
                    if(recent.Count>4)recent.Dequeue();
                    if(recent.Count==4)blocks.Add(recent.Sum()/4d);
                    energy=0;framesInHop=0;
                }
            }
            offset+=count;
        }
        if(blocks.Count==0)
        {
            double sum=recent.Sum()*hop+energy;
            int frames=recent.Count*hop+framesInHop;
            if(frames>0)blocks.Add(sum/frames);
        }
        double absolute=Math.Pow(10d,(-70d+.691d)/10d);
        var eligible=blocks.Where(x=>x>=absolute).ToArray();
        if(eligible.Length==0)throw new InvalidOperationException("silent PCM");
        double gate=Math.Max(absolute,eligible.Average()*.1d);
        double mean=eligible.Where(x=>x>=gate).Average();
        level=-.691d+10d*Math.Log10(mean);
        peakDb=20d*Math.Log10(Math.Max(peak,1e-12d));
    }
}
