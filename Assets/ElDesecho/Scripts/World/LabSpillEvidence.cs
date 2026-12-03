using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class LabSpillEvidence : MonoBehaviour {
    public const string DisplayName="Residuo negro reciente";
    Mesh surface;
    Material wet, vapor;
    Texture2D mist;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Subscribe() { SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded; }
    static void Loaded(Scene scene,LoadSceneMode mode) { Install(scene); }

    public static LabSpillEvidence Install(Scene scene) {
        if(scene.name!="C1_Laboratorio" || !scene.isLoaded) return null;
        foreach(var root in scene.GetRootGameObjects()) {
            var evidence=root.transform.Find("Pruebas");
            if(!evidence) continue;
            foreach(Transform spot in evidence) {
                var old=spot.Find("Fuga") ?? spot.Find("Fuga verde");
                if(!old) continue;
                var added=spot.Find(DisplayName);
                if(added) return added.GetComponent<LabSpillEvidence>();
                var shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader) return null;
                var go=new GameObject(DisplayName);
                go.transform.SetParent(spot,false);
                go.transform.SetPositionAndRotation(old.position+Vector3.up*.006f,old.rotation);
                var spill=go.AddComponent<LabSpillEvidence>();
                spill.Build(shader);
                old.gameObject.SetActive(false);
                return spill;
            }
        }
        return null;
    }

    void Build(Shader shader) {
        const int n=48,bands=4;
        var points=new Vector3[1+bands*n];
        var faces=new int[n*3+(bands-1)*n*6];
        points[0]=new Vector3(0,.025f,0);
        int f=0;
        for(int j=0;j<bands;j++) for(int i=0;i<n;i++) {
            float a=i*Mathf.PI*2/n,t=(j+1f)/bands;
            float shape=1f+.16f*Mathf.Sin(a*3+.8f)+.095f*Mathf.Sin(a*5-1.1f)+.05f*Mathf.Sin(a*11);
            float x=Mathf.Cos(a)*.62f*shape*t,z=Mathf.Sin(a)*.42f*shape*t;
            float h=Mathf.Lerp(.002f,.028f,1-t)+Mathf.Pow(1-t,2)*Mathf.Sin(a*5+j)*.010f;
            int k=1+j*n+i,next=1+j*n+(i+1)%n;
            points[k]=new Vector3(x,h,z);
            if(j==0) {faces[f++]=0;faces[f++]=next;faces[f++]=k;}
            else {
                faces[f++]=k-n;faces[f++]=next-n;faces[f++]=k;
                faces[f++]=k;faces[f++]=next-n;faces[f++]=next;
            }
        }
        surface=new Mesh{name="Borde organico y meniscos de residuo",vertices=points,triangles=faces};
        surface.RecalculateNormals();surface.RecalculateBounds();
        wet=new Material(shader){name="Baba negra humeda"};
        wet.SetColor("_BaseColor",new Color(.032f,.037f,.032f));
        wet.SetFloat("_Smoothness",.76f);wet.SetFloat("_Metallic",.20f);
        gameObject.AddComponent<MeshFilter>().sharedMesh=surface;
        var draw=gameObject.AddComponent<MeshRenderer>();draw.sharedMaterial=wet;
        draw.shadowCastingMode=ShadowCastingMode.Off;
        BuildVapor();
    }

    void BuildVapor() {
        var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if(!shader) return;
        const int side=32;
        mist=new Texture2D(side,side,TextureFormat.RGBA32,false,true){name="Bruma suave",wrapMode=TextureWrapMode.Clamp};
        var colors=new Color32[side*side];
        for(int y=0;y<side;y++)for(int x=0;x<side;x++) {
            var d=new Vector2((x+.5f)/side*2-1,(y+.5f)/side*2-1);
            float a=Mathf.Pow(Mathf.Clamp01(1-d.sqrMagnitude),2);
            colors[y*side+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(a*255));
        }
        mist.SetPixels32(colors);mist.Apply(false,true);
        vapor=new Material(shader){name="Vapor de residuo"};
        vapor.SetTexture("_BaseMap",mist);
        vapor.SetFloat("_Surface",1);vapor.SetFloat("_ZWrite",0);
        vapor.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        vapor.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        vapor.SetOverrideTag("RenderType","Transparent");
        vapor.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");vapor.renderQueue=(int)RenderQueue.Transparent;
        var go=new GameObject("Vapor leve sobre la muestra");
        go.transform.SetParent(transform,false);
        go.transform.localPosition=new Vector3(.04f,.052f,.015f);
        var ps=go.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.useAutoRandomSeed=false;ps.randomSeed=172;
        var main=ps.main;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(1.05f,1.6f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.14f,.30f);
        main.startSize=new ParticleSystem.MinMaxCurve(.10f,.23f);
        main.startColor=new Color(.45f,.57f,.48f,.28f);main.maxParticles=18;
        var emission=ps.emission;emission.rateOverTime=9f;
        var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=22;shape.radius=.17f;
        go.transform.localRotation=Quaternion.Euler(-90,0,0);
        var fade=ps.colorOverLifetime;fade.enabled=true;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.86f,.24f),new GradientAlphaKey(0,1)});
        fade.color=gradient;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapor;
        if(Application.isPlaying) ps.Play();
    }

    void OnDestroy() {
        Release(surface);Release(wet);Release(vapor);Release(mist);
    }
    static void Release(Object o) {
        if(!o) return;
        if(Application.isPlaying) Destroy(o);else DestroyImmediate(o);
    }
}
}
