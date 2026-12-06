using System;
using UnityEngine;

// Generated in the editor from the original PCM; never analyzes or rewrites
// music on the gameplay/DSP thread. Direct clip references avoid name collisions.
public sealed class RuruMusicLevels : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public AudioClip clip;
        public float gain=1f;
        public float integratedLevel;
        public float samplePeakDb;
    }

    public string signature;
    public float targetLevel;
    public Entry[] entries=Array.Empty<Entry>();
}

public static class RuruMusicMix
{
    private static RuruMusicLevels levels;
    private static bool loaded;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset(){levels=null;loaded=false;}

    public static float UserGain(float master,float music)
        =>Mathf.Clamp01(master)*Mathf.Clamp01(music);

    public static float CombinedGain(float master,float music,float compensation)
        =>UserGain(master,music)*Mathf.Clamp01(compensation);

    public static float Compensation(double measured,double target)
    {
        if(double.IsNaN(measured)||double.IsInfinity(measured)||
            double.IsNaN(target)||double.IsInfinity(target))return 1f;
        return (float)Math.Min(1d,Math.Pow(10d,(target-measured)/20d));
    }

    public static float ClipGain(AudioClip clip)
    {
        if(clip==null)return 1f;
        if(!loaded){levels=Resources.Load<RuruMusicLevels>("RuruMusicLevels");loaded=true;}
        if(levels!=null&&levels.entries!=null)
            foreach(var entry in levels.entries)
                if(entry!=null&&entry.clip==clip)return Mathf.Clamp01(entry.gain);
        return 1f;
    }

    public static float Gain(AudioClip clip,float master,float music)
        =>CombinedGain(master,music,ClipGain(clip));

    public static float CurrentGain(AudioClip clip)
    {
        var save=SaveManager.Instance;
        var data=save!=null?save.Data:null;
        return Gain(clip,data!=null?data.masterVolume:1f,data!=null?data.musicVolume:1f);
    }
}
