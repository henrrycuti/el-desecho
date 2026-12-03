using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Runtime-only presentation: reuse the authored crossroads and keep older scenes untouched.
public sealed class EarlySewerFork : MonoBehaviour {
    readonly List<UnityEngine.Object> own=new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded-=Install;
        SceneManager.sceneLoaded+=Install;
    }

    static void Install(Scene scene,LoadSceneMode mode) {
        if(mode!=LoadSceneMode.Single||ChapterManager.TestMode||!scene.isLoaded)return;
        if(scene.name==RouteCampaign.ForkScene) {
            var manager=ChapterManager.Instance;
            if(!manager||manager.Chapter!=RouteCampaign.First||!RouteCampaign.EarlyRoutesAvailable)return;
            var roots=scene.GetRootGameObjects();
            var doors=roots.SelectMany(g=>g.GetComponentsInChildren<Interactable>(true))
                .Where(a=>RouteCampaign.FromChoice(a.eventId)!=StoryRoute.Unselected).ToArray();
            if(doors.Length!=3)return;
            var owner=new GameObject("Cruce de alcantarillas C2").AddComponent<EarlySewerFork>();
            SceneManager.MoveGameObjectToScene(owner.gameObject,scene);
            owner.Build(doors,roots.SelectMany(g=>g.GetComponentsInChildren<SpawnPoint>(true)).FirstOrDefault(s=>s.id=="llegada"));
            var story=UnityEngine.Object.FindAnyObjectByType<ObjectiveManager>();
            if(story&&story.steps.Count>0) {
                var start=story.steps[0];
                start.objective="Elige un túnel";
                start.lines=Array.Empty<string>();
                start.dialogue=false;
                start.checkpoint=true;
                start.checkpointSpawn="llegada";
            }
            Debug.Log("EARLY_SEWER_FORK_READY: three exits; poster is decorative");
        } else if(scene.name.StartsWith("C3_Ruta_",StringComparison.Ordinal)||
                  scene.name.StartsWith("C4_Ruta_",StringComparison.Ordinal)||
                  scene.name.StartsWith("C5_Ruta_",StringComparison.Ordinal)) {
            var story=UnityEngine.Object.FindAnyObjectByType<ObjectiveManager>();
            if(!story||story.steps.Count!=5)return;
            var actions=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Interactable>(true)).ToArray();
            foreach(int index in new[]{0,2}) {
                var step=story.steps[index];
                var item=Array.Find(actions,i=>i.eventId==step.completeOn);
                if(!item||!step.marker)continue;
                item.gameObject.AddComponent<SewerWalkStep>().item=item;
                // Keep the authored goal label and lines; reaching it now completes the waypoint.
            }
        }
    }

    void Build(Interactable[] exits,SpawnPoint arrival) {
        var center=new Vector3(30f,0,-24f);
        foreach(var exit in exits) {
            var direction=(exit.transform.position-center);direction.y=0;
            if(direction.sqrMagnitude<.01f)continue;
            direction.Normalize();
            var gate=new GameObject("Bifurcación al caminar: "+exit.eventId).transform;
            gate.SetParent(transform,false);
            gate.SetPositionAndRotation(exit.transform.position-direction*2.2f,Quaternion.LookRotation(direction));
            gate.position=new Vector3(gate.position.x,1.05f,gate.position.z);
            var trigger=gate.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger=true;
            trigger.size=new Vector3(5.1f,2.6f,1.05f);
            gate.gameObject.AddComponent<SewerEarlyExit>().choice=exit;
        }

        var board=new GameObject("Cartel decorativo ALCANTARILLAS").transform;
        board.SetParent(transform,false);
        var point=arrival?arrival.transform.position:new Vector3(30,0,-48);
        // Put it by the arrival, on the right-hand wall; no collider or interaction is created.
        board.SetPositionAndRotation(new Vector3(point.x+2.28f,1.76f,point.z+4.1f),Quaternion.Euler(0,90f,0));
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        if(!lit)return;
        var back=new Material(lit){name="Chapa del plano viejo"};
        back.SetColor("_BaseColor",new Color(.12f,.112f,.08f));
        back.SetFloat("_Smoothness",.09f);
        own.Add(back);
        Box(board,"Marco oxidado",Vector3.zero,new Vector3(1.80f,1.24f,.07f),back);
        var print=new Material(lit){name="Plano falso impreso"};
        var raster=Diagram();
        print.SetTexture("_BaseMap",raster);
        print.SetColor("_BaseColor",new Color(.83f,.76f,.60f));
        print.SetTexture("_EmissionMap",raster);
        print.SetColor("_EmissionColor",new Color(.20f,.17f,.11f));
        print.EnableKeyword("_EMISSION");
        print.SetFloat("_Smoothness",.02f);
        own.Add(print);
        Box(board,"Imagen sin ruta real",new Vector3(0,-.03f,-.052f),new Vector3(1.66f,1.13f,.04f),print);
        Label(board,"ALCANTARILLAS",new Vector3(0,.405f,-.077f),.039f,new Color(.91f,.81f,.59f));
        Label(board,"ADVERTENCIA: PLANO NO VIGENTE",new Vector3(0,-.417f,-.077f),.020f,new Color(1f,.72f,.33f));
        Label(board,"NO USAR PARA EVACUACIÓN",new Vector3(0,-.492f,-.077f),.017f,new Color(.95f,.80f,.56f));
    }

    Texture2D Diagram() {
        const int w=160,h=104;
        var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Esquema falso de alcantarillas",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[w*h];
        var paper=new Color32(89,79,58,255);var ink=new Color32(192,176,128,255);
        var dark=new Color32(51,45,34,255);
        var rng=new System.Random(138);
        for(int i=0;i<pixels.Length;i++) {
            byte grime=(byte)rng.Next(0,13);
            pixels[i]=new Color32((byte)(paper.r-grime),(byte)(paper.g-grime),(byte)(paper.b-grime),255);
        }
        void Segment(int x,int y,int dx,int dy,int length,Color32 tint) {
            for(int i=0;i<=length;i++)for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++) {
                int px=x+dx*i+a,py=y+dy*i+b;
                if(px>=0&&px<w&&py>=0&&py<h)pixels[py*w+px]=tint;
            }
        }
        Segment(9,20,1,0,142,dark);Segment(9,81,1,0,142,dark);
        Segment(9,20,0,1,61,dark);Segment(151,20,0,1,61,dark);
        // Invented, incomplete geometry. It intentionally does not encode any playable route.
        int[,] edges={{15,30,1,0,72},{15,30,0,1,34},{15,64,1,0,28},{43,49,0,1,23},{43,49,1,0,29},{72,49,0,1,17},
            {53,38,0,1,11},{87,30,0,1,36},{72,66,1,0,42},{104,36,0,1,18},{104,36,1,0,29},{133,36,0,1,36},
            {114,54,0,1,12},{114,54,1,0,33},{133,72,1,0,11},{22,72,1,0,48},{93,43,1,0,11}};
        for(int i=0;i<edges.GetLength(0);i++)Segment(edges[i,0],edges[i,1],edges[i,2],edges[i,3],edges[i,4],ink);
        for(int y=28;y<38;y++)for(int i=-1;i<=1;i++)pixels[y*w+120+i]=new Color32(204,109,55,255);
        texture.SetPixels32(pixels); texture.Apply(false,true);own.Add(texture);return texture;
    }

    static void Box(Transform parent,string label,Vector3 pos,Vector3 size,Material mat) {
        var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);panel.name=label;
        panel.transform.SetParent(parent,false);
        panel.transform.localPosition=pos;panel.transform.localScale=size;
        var collider=panel.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
        panel.GetComponent<Renderer>().sharedMaterial=mat;
    }
    static void Label(Transform parent,string value,Vector3 pos,float size,Color color) {
        var go=new GameObject(value);
        go.transform.SetParent(parent,false);
        go.transform.localPosition=pos;
        var text=go.AddComponent<TextMesh>();
        text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(text.font)go.GetComponent<Renderer>().sharedMaterial=text.font.material;
        text.text=value;text.fontSize=48;text.characterSize=size;text.anchor=TextAnchor.MiddleCenter;
        text.alignment=TextAlignment.Center;text.color=color;
    }
    void OnDestroy(){foreach(var asset in own)if(asset)Destroy(asset);}
}

public sealed class SewerEarlyExit : MonoBehaviour {
    public Interactable choice;
    void OnTriggerEnter(Collider other)=>Commit(other);
    void OnTriggerStay(Collider other)=>Commit(other);
    void Commit(Collider other) {
        var story=ChapterManager.Instance;
        if(!choice||!story||story.Busy||story.SelectedRoute!=StoryRoute.Unselected||
            !other.GetComponentInParent<FirstPersonController>())return;
        choice.Use();
    }
}

}
