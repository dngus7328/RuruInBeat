#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;

// Editor-only PCM analysis. No guessed notes are inserted into the spectrum.
// Existing tempo maps are a prior for tracking, not a claim of measured tempo.
public static class RuruAudioChartAnalysis
{
    [Serializable] public sealed class Onset
    {
        public float seconds, strength, low, middle, high, energy;
    }
    [Serializable] public sealed class Beat
    {
        public int index;
        public float priorSeconds, seconds, localBpm, errorSeconds;
        public bool observed;
    }
    [Serializable] public sealed class TempoCandidate
    {
        public float bpm, correlation;
    }
    [Serializable] public sealed class Section
    {
        public float startSeconds, endSeconds, rms, onsetsPerSecond;
        public int startBeat, endBeat;
    }
    [Serializable] public sealed class Analysis
    {
        public string audioPath, audioDependencyHash;
        public string method="Hann STFT positive log-spectral flux; adaptive novelty peaks; independent tempo autocorrelation; existing tempo-map anchored beat tracking";
        public int sampleRate, originalSampleRate, fftSize, hopSamples;
        public float duration, priorBpm, phaseCorrectionSeconds, observedBeatFraction;
        public List<Onset> onsets=new List<Onset>();
        public List<Beat> beats=new List<Beat>();
        public List<TempoCandidate> bpmCandidates=new List<TempoCandidate>();
        public List<Section> sections=new List<Section>();
        [NonSerialized] public float[] rmsFrames;
        [NonSerialized] public float[] noveltyFrames;
        [NonSerialized] public float[] spectrumDb, waveformMin, waveformMax, spectrumEdgesHz;
        [NonSerialized] public int spectrumBands, spectrumStride;
    }

    public static Analysis AnalyzeAsset(MouseModeChartAsset asset, bool detailed = false)
    {
        if(asset==null||asset.song==null||asset.data==null)
            throw new InvalidOperationException("Chart or source AudioClip missing.");
        string source=AssetDatabase.GetAssetPath(asset.song);
        if(string.IsNullOrEmpty(source))throw new InvalidOperationException("AudioClip is not an imported asset.");
        // Work on an independent, temporary import. Never change original
        // AudioImporter, meta/GUID, compression or production sound data.
        string folder="__RuruAudioAnalysisTemp_"+Guid.NewGuid().ToString("N");
        string root="Assets/"+folder;
        string copy=root+"/"+System.IO.Path.GetFileName(source);
        string guid=AssetDatabase.CreateFolder("Assets",folder);
        if(string.IsNullOrEmpty(guid))throw new InvalidOperationException("Could not create temporary audio folder.");
        try
        {
            if(!AssetDatabase.CopyAsset(source,copy))throw new InvalidOperationException("Cannot copy "+source);
            var importer=AssetImporter.GetAtPath(copy) as AudioImporter;
            if(importer==null)throw new InvalidOperationException("AudioImporter missing: "+copy);
            AudioImporterSampleSettings settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings=settings;
            foreach(string platform in new[]{"Standalone","Android","iPhone","WebGL"})
                if(importer.ContainsSampleSettingsOverride(platform))importer.ClearSampleSettingOverride(platform);
            importer.loadInBackground=false;
            importer.SaveAndReimport();
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(copy);
            if(clip==null)throw new InvalidOperationException("Temporary PCM import failed.");
            if(clip.loadState!=AudioDataLoadState.Loaded)clip.LoadAudioData();
            if(clip.loadState!=AudioDataLoadState.Loaded)throw new InvalidOperationException("PCM failed to load synchronously.");
            int rate;
            float[] pcm=ReadMono(clip,out rate);
            Analysis analysis=AnalyzePcm(pcm,rate,asset.data,detailed);
            analysis.audioPath=source;
            analysis.audioDependencyHash=AssetDatabase.GetAssetDependencyHash(source).ToString();
            analysis.originalSampleRate=clip.frequency;
            float sourceDuration=asset.song.samples/(float)asset.song.frequency;
            if(Mathf.Abs(analysis.duration-sourceDuration)>.06f)throw new InvalidOperationException("PCM import duration differs from source.");
            analysis.duration=sourceDuration;
            return analysis;
        }
        finally
        {
            if(!AssetDatabase.DeleteAsset(root))
                Debug.LogWarning("[Audio Chart] Remove temporary folder if it remains: "+root);
        }
    }

    private static float[] ReadMono(AudioClip clip,out int rate)
    {
        int stride=clip.frequency>=40000?2:1;
        rate=clip.frequency/stride;
        int frames=clip.samples,channels=clip.channels;
        if(frames<=0||channels<=0||rate<=0)throw new InvalidOperationException("Empty audio.");
        float[] mono=new float[(frames+stride-1)/stride];
        const int block=8192;
        for(int offset=0;offset<frames;offset+=block)
        {
            int count=Math.Min(block,frames-offset);
            var buffer=new float[count*channels];
            if(!clip.GetData(buffer,offset))throw new InvalidOperationException("AudioClip.GetData failed.");
            for(int i=0;i<count;i++)
            {
                float sum=0;
                for(int channel=0;channel<channels;channel++)sum+=buffer[i*channels+channel];
                mono[(offset+i)/stride]+=sum/(channels*(float)stride);
            }
        }
        return mono;
    }

    private const int N=1024, Hop=128;
    public static Analysis AnalyzePcm(float[] mono,int rate,MouseModeChartData prior, bool detailed = false)
    {
        if(mono==null||rate<8000||mono.Length<rate||prior==null||prior.bpm<=0)
            throw new ArgumentException("At least one second of PCM and a valid tempo-map prior are required.");
        int count=1+(mono.Length-1)/Hop;
        const int bands=32, stride=4;
        int cells=(count+stride-1)/stride;
        float[] spectrum=detailed?new float[cells*bands]:null;
        float[] edges=detailed?new float[bands+1]:null;
        float[] waveMin=detailed?new float[cells]:null,waveMax=detailed?new float[cells]:null;
        int[] binBand=detailed?new int[N/2+1]:null;
        if(detailed)
        {
            for(int b=0;b<=bands;b++)edges[b]=45f*Mathf.Pow(Mathf.Min(11000f,rate*.5f)/45f,b/(float)bands);
            for(int k=1;k<=N/2;k++)binBand[k]=Mathf.Clamp(Mathf.FloorToInt(bands*Mathf.Log((k*rate/(float)N)/45f)/Mathf.Log(edges[bands]/45f)),0,bands-1);
            for(int i=0;i<spectrum.Length;i++)spectrum[i]=-100f;
            for(int i=0;i<mono.Length;i++){int f=i/(Hop*stride);waveMin[f]=Mathf.Min(waveMin[f],mono[i]);waveMax[f]=Mathf.Max(waveMax[f],mono[i]);}
        }
        float[] flux=new float[count],rms=new float[count],lo=new float[count],mid=new float[count],hi=new float[count];
        float[] real=new float[N],imag=new float[N],prev=new float[N/2+1],window=new float[N];
        int[] bitReverse=new int[N];
        float[] cos=new float[N/2],sin=new float[N/2];
        for(int i=0;i<N;i++)
        {
            window[i]=.5f-.5f*Mathf.Cos(2f*Mathf.PI*i/(N-1));
            int value=i,reverse=0;
            for(int bit=0;bit<10;bit++){reverse=(reverse<<1)|(value&1);value>>=1;}
            bitReverse[i]=reverse;
        }
        for(int i=0;i<N/2;i++){double angle=-2*Math.PI*i/N;cos[i]=(float)Math.Cos(angle);sin[i]=(float)Math.Sin(angle);}
        for(int f=0;f<count;f++)
        {
            // Center each analysis frame on its reported time; zero-pad edges.
            int center=f*Hop;
            float energy=0;
            for(int i=0;i<N;i++)
            {
                int index=center+i-N/2;
                float sample=index>=0&&index<mono.Length?mono[index]:0;
                energy+=sample*sample;
                real[bitReverse[i]]=sample*window[i];
                imag[bitReverse[i]]=0;
            }
            rms[f]=Mathf.Sqrt(energy/N);
            for(int length=2;length<=N;length<<=1)
            {
                int half=length/2,step=N/length;
                for(int i=0;i<N;i+=length)
                    for(int j=0;j<half;j++)
                    {
                        int a=i+j,b=a+half,k=j*step;
                        float tr=cos[k]*real[b]-sin[k]*imag[b],ti=sin[k]*real[b]+cos[k]*imag[b];
                        real[b]=real[a]-tr;imag[b]=imag[a]-ti;
                        real[a]+=tr;imag[a]+=ti;
                    }
            }
            for(int k=1;k<=N/2;k++)
            {
                float hz=k*rate/(float)N;
                if(hz<45||hz>11000)continue;
                float magnitude=Mathf.Sqrt(real[k]*real[k]+imag[k]*imag[k])/N;
                if(detailed)
                {
                    int index=(f/stride)*bands+binBand[k];
                    spectrum[index]=Mathf.Max(spectrum[index],20f*Mathf.Log10(Mathf.Max(.00001f,magnitude*4f)));
                }
                float log=Mathf.Log(1f+80f*magnitude);
                float delta=Mathf.Max(0f,log-prev[k]);
                prev[k]=log;
                if(hz<220)lo[f]+=delta;
                else if(hz<2300)mid[f]+=delta;
                else hi[f]+=delta;
            }
            // Weight bands so broadband treble does not bury kick transients.
            lo[f]*=3.2f;mid[f]*=1.2f;hi[f]*=.7f;
            flux[f]=lo[f]+mid[f]+hi[f];
            if(f==0)flux[f]=lo[f]=mid[f]=hi[f]=0;
        }
        float frameSeconds=Hop/(float)rate;
        var result=new Analysis{sampleRate=rate,fftSize=N,hopSamples=Hop,duration=mono.Length/(float)rate,
            priorBpm=prior.bpm,rmsFrames=rms,noveltyFrames=new float[count],spectrumDb=spectrum,
            waveformMin=waveMin,waveformMax=waveMax,spectrumEdgesHz=edges,spectrumBands=detailed?bands:0,spectrumStride=detailed?stride:0};
        float noise=Percentile(rms,.12f);
        if(flux.Max()<.0001f||rms.Max()<.00001f)
            return result; // silence must not produce fabricated beat/onset events
        double[] cumulative=new double[count+1],squared=new double[count+1];
        for(int i=0;i<count;i++){cumulative[i+1]=cumulative[i]+flux[i];squared[i+1]=squared[i]+flux[i]*flux[i];}
        int radius=Mathf.Max(3,Mathf.RoundToInt(.18f/frameSeconds));
        for(int i=1;i<count-1;i++)
        {
            int a=Math.Max(0,i-radius),b=Math.Min(count,i+radius+1);
            double mean=(cumulative[b]-cumulative[a])/(b-a);
            double variance=Math.Max(0,(squared[b]-squared[a])/(b-a)-mean*mean);
            result.noveltyFrames[i]=Mathf.Max(0,flux[i]-(float)(mean+.25*Math.Sqrt(variance)));
        }
        float noveltyRef=Mathf.Max(.0001f,Percentile(result.noveltyFrames.Where(x=>x>0f).ToArray(),.75f));
        int peakRadius=Math.Max(1,Mathf.RoundToInt(.025f/frameSeconds));
        int separation=Math.Max(1,Mathf.RoundToInt(.055f/frameSeconds));
        int previous=-separation;
        for(int i=1;i<count-1;i++)
        {
            float value=result.noveltyFrames[i];
            if(value<noveltyRef*.19f||rms[i]<Mathf.Max(.00002f,noise*.55f))continue;
            bool peak=true;
            for(int j=Math.Max(0,i-peakRadius);j<=Math.Min(count-1,i+peakRadius);j++)
                if(result.noveltyFrames[j]>value){peak=false;break;}
            if(!peak)continue;
            if(i-previous<separation)
            {
                if(value<=result.noveltyFrames[previous])continue;
                result.onsets.RemoveAt(result.onsets.Count-1);
            }
            previous=i;
            // Centered spectral novelty detects a transient region, not a
            // sample-exact instrumental onset. Preserve measured timestamps.
            float time=Mathf.Clamp(i*frameSeconds,0,result.duration);
            float band=Mathf.Max(.0001f,lo[i]+mid[i]+hi[i]);
            result.onsets.Add(new Onset{seconds=time,strength=Mathf.Clamp01(value/(noveltyRef*1.35f)),
                low=lo[i]/band,middle=mid[i]/band,high=hi[i]/band,energy=rms[i]});
        }
        result.bpmCandidates=FindTempo(result.noveltyFrames,frameSeconds);
        TrackBeats(result,prior);
        BuildSections(result);
        return result;
    }

    private static float Percentile(float[] input,float p)
    {
        if(input.Length==0)return 0;
        float[] values=(float[])input.Clone();
        Array.Sort(values);
        return values[Mathf.Clamp(Mathf.RoundToInt(p*(values.Length-1)),0,values.Length-1)];
    }
    private static List<TempoCandidate> FindTempo(float[] novelty,float step)
    {
        // Downsample the novelty envelope to approximately 10–12 ms.
        int stride=Math.Max(1,Mathf.RoundToInt(.012f/step));
        int size=novelty.Length/stride;
        if(size<32)return new List<TempoCandidate>();
        float[] envelope=new float[size];
        for(int i=0;i<size;i++)for(int j=0;j<stride;j++)envelope[i]=Mathf.Max(envelope[i],novelty[i*stride+j]);
        float mean=envelope.Average();
        for(int i=0;i<size;i++)envelope[i]-=mean;
        float dt=step*stride;
        int minLag=Math.Max(2,Mathf.FloorToInt(60f/(300f*dt))),maxLag=Math.Min(size/3,Mathf.CeilToInt(60f/(55f*dt)));
        var scores=new float[maxLag+1];
        for(int lag=minLag;lag<=maxLag;lag++)
        {
            double a=0,b=0,c=0;
            for(int i=lag;i<size;i++){double x=envelope[i],y=envelope[i-lag];a+=x*y;b+=x*x;c+=y*y;}
            scores[lag]=(float)(a/Math.Sqrt(Math.Max(1e-15,b*c)));
        }
        var peaks=new List<TempoCandidate>();
        for(int lag=minLag+1;lag<maxLag;lag++)
        {
            float s=scores[lag];
            if(s<=0||s<scores[lag-1]||s<scores[lag+1])continue;
            float denom=scores[lag-1]-2*s+scores[lag+1];
            float correction=Mathf.Abs(denom)>.00001f?Mathf.Clamp(.5f*(scores[lag-1]-scores[lag+1])/denom,-.5f,.5f):0f;
            peaks.Add(new TempoCandidate{bpm=60f/((lag+correction)*dt),correlation=s});
        }
        return peaks.OrderByDescending(x=>x.correlation).Take(6).ToList();
    }

    public static Onset Nearest(Analysis a,float seconds,float radius)
    {
        int lo=0,hi=a.onsets.Count;
        while(lo<hi){int m=(lo+hi)/2;if(a.onsets[m].seconds<seconds)lo=m+1;else hi=m;}
        Onset best=null;float error=radius+.000001f;
        for(int i=Math.Max(0,lo-1);i<Math.Min(a.onsets.Count,lo+1);i++)
        {
            float d=Mathf.Abs(a.onsets[i].seconds-seconds);
            if(d<error){error=d;best=a.onsets[i];}
        }
        return best;
    }

    private static void TrackBeats(Analysis a,MouseModeChartData prior)
    {
        var residuals=new List<float>();
        int last=Mathf.Min(100000,Mathf.FloorToInt((float)MouseModeChartTiming.SecondsToBeat(prior,a.duration)));
        for(int i=0;i<=last;i++)
        {
            float t=(float)MouseModeChartTiming.BeatToSeconds(prior,i);
            float period=(float)MouseModeChartTiming.SecondsPerBeatAt(prior,i);
            var n=Nearest(a,t,Mathf.Min(.11f,period*.25f));
            if(n!=null&&n.strength>.42f)residuals.Add(n.seconds-t);
        }
        residuals.Sort();
        float phase=residuals.Count>0?residuals[residuals.Count/2]:0;
        a.phaseCorrectionSeconds=phase;
        float filtered=phase,previous=-1;int observed=0;
        for(int i=0;i<=last;i++)
        {
            float t=(float)MouseModeChartTiming.BeatToSeconds(prior,i);
            float period=(float)MouseModeChartTiming.SecondsPerBeatAt(prior,i);
            var n=Nearest(a,t+filtered,Mathf.Min(.085f,period*.22f));
            bool hit=n!=null&&n.strength>=.25f&&n.seconds>previous+period*.45f;
            if(hit){filtered=Mathf.Lerp(filtered,Mathf.Clamp(n.seconds-t,phase-.10f,phase+.10f),.25f);observed++;}
            float seconds=hit?n.seconds:t+filtered;
            if(seconds<0||seconds>a.duration)continue;
            seconds=Mathf.Max(seconds,previous+period*.45f);
            if(seconds>a.duration)break;
            a.beats.Add(new Beat{index=i,priorSeconds=t,seconds=seconds,observed=hit,errorSeconds=seconds-t,localBpm=60f/period});
            previous=seconds;
        }
        for(int i=0;i<a.beats.Count;i++)
        {
            int x=Math.Max(0,i-4),y=Math.Min(a.beats.Count-1,i+4);
            if(y>x&&a.beats[y].seconds>a.beats[x].seconds)
                a.beats[i].localBpm=60f*(a.beats[y].index-a.beats[x].index)/(a.beats[y].seconds-a.beats[x].seconds);
        }
        a.observedBeatFraction=a.beats.Count==0?0:observed/(float)a.beats.Count;
    }
    private static void BuildSections(Analysis a)
    {
        for(int i=0;i<a.beats.Count-1;i+=8)
        {
            int end=Math.Min(a.beats.Count-1,i+8);
            float from=a.beats[i].seconds,to=end==a.beats.Count-1?a.duration:a.beats[end].seconds;
            if(to-from<.05f)continue;
            int count=a.onsets.Count(x=>x.seconds>=from&&x.seconds<to);
            a.sections.Add(new Section{startSeconds=from,endSeconds=to,startBeat=a.beats[i].index,
                endBeat=a.beats[end].index,rms=MeanRms(a,from,to),onsetsPerSecond=count/(to-from)});
        }
    }
    public static float MeanRms(Analysis a,float from,float to)
    {
        if(a.rmsFrames==null||a.rmsFrames.Length==0)return 0;
        float step=a.hopSamples/(float)a.sampleRate;
        int first=Mathf.Clamp(Mathf.CeilToInt(from/step),0,a.rmsFrames.Length-1);
        int end=Mathf.Clamp(Mathf.FloorToInt(to/step),first,a.rmsFrames.Length-1);
        double sum=0;for(int i=first;i<=end;i++)sum+=a.rmsFrames[i];
        return (float)(sum/(end-first+1));
    }
}
#endif
