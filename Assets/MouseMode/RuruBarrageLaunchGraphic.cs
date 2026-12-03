using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Compact local emission feedback. No paths, target reticles or safe-route UI.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruBarrageLaunchGraphic : MaskableGraphic
{
    private struct Cue { public Vector2 origin, direction; public float alpha; public bool remote; }
    private readonly List<Cue> cues=new List<Cue>(64);
    private bool hadCues;
    public static float PreviewAmount(double now,double start,double launch)
    {
        if(now<start||now>=launch)return 0f;
        return Mathf.Lerp(.35f,1f,Mathf.Clamp01((float)((now-start)/System.Math.Max(.001d,launch-start))));
    }
    public static Vector2 CueCenter(Vector2 origin,Vector2 direction,bool remote)
    { return remote?origin:origin+direction.normalized*26f; }
    public void BeginFrame(){cues.Clear();}
    public void AddCue(Vector2 origin,Vector2 direction,float alpha,bool remote)
    {
        if(alpha<=.001f)return;
        direction=direction.sqrMagnitude>.001f?direction.normalized:Vector2.down;
        for(int i=0;i<cues.Count;i++)
        {
            Cue c=cues[i];
            if(c.remote!=remote||(c.origin-origin).sqrMagnitude>28f*28f)continue;
            c.direction=(c.direction+direction).normalized;
            c.alpha=Mathf.Max(c.alpha,alpha);cues[i]=c;return;
        }
        cues.Add(new Cue{origin=origin,direction=direction,alpha=Mathf.Clamp01(alpha),remote=remote});
    }
    public void EndFrame(){if(cues.Count>0||hadCues)SetVerticesDirty();hadCues=cues.Count>0;}
    private static void Triangle(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Color dim,Color bright)
    {
        int i=vh.currentVertCount;
        vh.AddVert(a,dim,Vector2.zero);vh.AddVert(b,dim,Vector2.zero);vh.AddVert(c,bright,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        foreach(Cue cue in cues)
        {
            Vector2 dir=cue.direction.sqrMagnitude>.001f?cue.direction:Vector2.down;
            Vector2 n=new Vector2(-dir.y,dir.x);
            Vector2 c=CueCenter(cue.origin,dir,cue.remote);
            Color bright=new Color(1f,.70f,.72f,cue.alpha*.92f);
            Color dim=new Color(.93f,.33f,.49f,cue.alpha*.24f);
            float span=cue.remote?12f:9f;
            for(int sign=-1;sign<=1;sign+=2)
                Triangle(vh,c+n*span*sign-dir*5f,c+n*(span+5f)*sign-dir*4f,
                    c+n*span*.4f*sign+dir*6f,dim,bright);
            Triangle(vh,c-dir*8f-n*3f,c-dir*8f+n*3f,c+dir*6f,dim,bright);
        }
    }
}
