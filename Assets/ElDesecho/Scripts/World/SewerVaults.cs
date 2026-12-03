using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class SewerVaults : MonoBehaviour {
    const int Steps = 16;
    const float Half = 3f;
    static readonly Vector2Int[] Sides = {
        Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down
    };
    readonly List<Object> owned = new();
    readonly Dictionary<(int,float),Mesh> vaults = new();
    readonly Dictionary<string,GameObject> parts = new();
    Material rust, dark, trim;
    public int VaultCount { get; private set; }
    public int PropCount { get; private set; }
    public int ImportedCount { get; private set; }

    sealed class Tile {
        public Transform cell, roof;
        public Renderer renderer;
        public int mask;
        public float top;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }
    static void Loaded(Scene scene, LoadSceneMode mode) => Install(scene);

    public static SewerVaults Install(Scene scene) {
        string group = scene.name switch {
            "P1_Alcantarilla" => "Tuneles",
            "C2_TresCaminos" or "C3_Investigacion" or "C4_PuertaSalida" => "Alcantarilla",
            _ => null
        };
        if (group == null || !scene.isLoaded) return null;
        foreach (var root in scene.GetRootGameObjects()) {
            var tunnels = root.name == group ? root.transform : root.transform.Find(group);
            if (!tunnels) continue;
            var prior = tunnels.GetComponentInChildren<SewerVaults>(true);
            if (prior) return prior;
            var artist = new GameObject("Bovedas y tuberias averiadas");
            artist.transform.SetParent(tunnels, false);
            var vaults = artist.AddComponent<SewerVaults>();
            vaults.Build(tunnels);
            return vaults;
        }
        return null;
    }

    void Build(Transform tunnels) {
        var tiles = new Dictionary<Vector2Int,Tile>();
        foreach (Transform cell in tunnels) {
            if (!cell.name.StartsWith("Celda ")) continue;
            var roof = cell.Find("Techo");
            if (!roof || !roof.TryGetComponent<Renderer>(out var renderer)
                || !renderer.enabled || !roof.gameObject.activeInHierarchy
                || Mathf.Abs(roof.localScale.x - 6f) > .02f || Mathf.Abs(roof.localScale.z - 6f) > .02f)
                continue;
            var p = cell.localPosition;
            tiles[new Vector2Int(Mathf.RoundToInt(p.x/6),Mathf.RoundToInt(p.z/6))] =
                new Tile { cell=cell, roof=roof, renderer=renderer, top=roof.localPosition.y-roof.localScale.y*.5f-.016f };
        }
        if (tiles.Count == 0) return;
        rust = Metal("CoatedMetalPaint_Rusted", new Color(.62f,.51f,.39f));
        dark = Metal("ThinPipe",new Color(.47f,.48f,.39f));
        trim = Metal("PipeComplex",new Color(.50f,.56f,.48f));
        foreach (var (key,tile) in tiles) {
            for (int side=0; side<4; side++) {
                var d=Sides[side];
                if (!Wall(tile.cell,d) && (!tiles.TryGetValue(key+d,out var next) || !Wall(next.cell,-d)))
                    tile.mask |= 1 << side;
            }
            if (tile.mask == 0) tile.mask = 15; // A sealed room can still have a vault.
        }

        foreach (var (key,tile) in tiles) {
            var node = new GameObject("Boveda ovalada visual");
            node.transform.SetParent(tile.cell,false);
            var cache = (tile.mask,tile.top);
            if (!vaults.TryGetValue(cache,out var mesh)) {
                mesh=Arch(tile.mask,tile.top);
                vaults.Add(cache,mesh); owned.Add(mesh);
            }
            Draw(node,mesh,tile.renderer.sharedMaterial);
            tile.renderer.enabled=false; // Keep its original gameplay collider and baked route.
            VaultCount++;
            for (int side=0;side<4;side++) {
                if ((tile.mask&(1<<side))==0) continue;
                if (!tiles.TryGetValue(key+Sides[side],out var next) || tile.top-next.top < .05f) continue;
                var transition=Transition(side,tile.top,next.top);
                var band=new GameObject("Frente entre bovedas");
                band.transform.SetParent(node.transform,false);
                owned.Add(transition);
                Draw(band,transition,tile.renderer.sharedMaterial);
                band.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
            uint hash=unchecked((uint)(key.x*73856093 ^ key.y*19349663));
            bool entrance=tunnels.gameObject.scene.name=="P1_Alcantarilla" && key==new Vector2Int(2,-1);
            if (tile.top>4.15f || (!entrance && hash%4!=1)) continue;
            int first=entrance?3:(int)((hash>>7)%4);
            for(int shift=0;shift<4;shift++) {
                var wall=Sides[(first+shift)%4];
                if (!Wall(tile.cell,wall)) continue;
                Decorate(node.transform,wall,entrance?0:(int)((hash>>4)%4),entrance);
                break;
            }
        }
    }

    static bool Wall(Transform cell,Vector2Int direction) {
        foreach (Transform wall in cell) {
            if (wall.name!="Muro" || !wall.gameObject.activeInHierarchy) continue;
            var p=wall.localPosition;
            var scale=wall.localScale;
            if (p.x*direction.x+p.z*direction.y>2.45f &&
                (direction.x==0?scale.x:scale.z)>5.5f) return true;
        }
        return false;
    }

    static float Profile(float across,float top) {
        float radius=2.48f;
        float normalized=Mathf.Min(1,across/radius);
        return top - 1.29f*(1-Mathf.Sqrt(1-normalized*normalized));
    }

    static float Height(float x,float z,int mask,float top) {
        // A dead end keeps the same barrel profile all the way to its end wall.
        // This leaves room for overhead doors and their original safety signs.
        if ((mask & 12) == 0) return Profile(Mathf.Abs(z),top);
        if ((mask & 3) == 0) return Profile(Mathf.Abs(x),top);
        Vector2 p=new(x,z);
        float distance=5;
        for(int side=0;side<4;side++) {
            if ((mask&(1<<side))==0) continue;
            Vector2 d=Sides[side];
            distance=Mathf.Min(distance,(p-d*Mathf.Max(0,Vector2.Dot(p,d))).magnitude);
        }
        return Profile(distance,top);
    }

    static Mesh Arch(int mask,float top) {
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var tris=new List<int>();
        for(int j=0;j<=Steps;j++) for(int i=0;i<=Steps;i++) {
            float x=6f*i/Steps-Half,z=6f*j/Steps-Half;
            vertices.Add(new Vector3(x,Height(x,z,mask,top),z));
            uv.Add(new Vector2((x+Half)/6f,(z+Half)/6f));
            if (i==Steps || j==Steps) continue;
            int a=j*(Steps+1)+i,b=a+1,c=a+Steps+1,d=c+1;
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(b); tris.Add(d); tris.Add(c);
        }
        return Make("Intradós elíptico",vertices,uv,tris);
    }

    static Mesh Transition(int side,float top,float lower) {
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var tris=new List<int>();
        Vector2 wall=Sides[side],along=new(-wall.y,wall.x);
        for(int i=0;i<=Steps;i++) {
            float x=6f*i/Steps-Half;
            Vector2 p=wall*(Half-.003f)+along*x;
            vertices.Add(new Vector3(p.x,Profile(Mathf.Abs(x),lower)-.009f,p.y));
            vertices.Add(new Vector3(p.x,Profile(Mathf.Abs(x),top)+.009f,p.y));
            uv.Add(new Vector2(i/(float)Steps,0));
            uv.Add(new Vector2(i/(float)Steps,(top-lower)/6f));
            if (i==Steps) continue;
            int a=i*2,b=a+1,c=a+2,d=a+3;
            tris.Add(a);tris.Add(c);tris.Add(b);tris.Add(c);tris.Add(d);tris.Add(b);
        }
        int original=vertices.Count;
        vertices.AddRange(vertices.ToArray()); uv.AddRange(uv.ToArray());
        int front=tris.Count;
        for(int i=0;i<front;i+=3) {
            tris.Add(tris[i]+original); tris.Add(tris[i+2]+original); tris.Add(tris[i+1]+original);
        }
        return Make("Testero de desnivel",vertices,uv,tris);
    }

    static Mesh Make(string label,List<Vector3> vertices,List<Vector2> uv,List<int> tris) {
        var mesh=new Mesh{name=label};
        mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(tris,0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return mesh;
    }

    static void Draw(GameObject go,Mesh mesh,Material material) {
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>();
        r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
    }

    void Decorate(Transform parent,Vector2Int side,int layout,bool entrance) {
        Vector3 outwards=new(side.x,0,side.y),along=new(-side.y,0,side.x);
        Quaternion fit=Quaternion.LookRotation(along);
        Vector3 P(float depth,float height,float run) => outwards*depth+Vector3.up*height+along*run;
        if (layout==0 || layout==1) {
            Add(parent,"Recto",P(2.21f,2.02f,-1.22f),fit*Quaternion.Euler(layout==0?5:0,0,0),new Vector3(.72f,.72f,.73f),rust);
            Add(parent,"Brida",P(2.21f,1.99f,-.14f),fit,Vector3.one*.78f,rust);
            Add(parent,"Codo",P(2.17f,1.86f,.30f),fit*Quaternion.Euler(18,0,16),Vector3.one*.58f,rust);
            Add(parent,"DesgarradoA",P(1.91f,1.61f,1.04f),fit*Quaternion.Euler(36,-20,17),Vector3.one*.80f,rust);
            Add(parent,"Abrazadera",P(2.21f,2.02f,-1.64f),fit,Vector3.one*.88f,rust);
            if (layout==0)
                Add(parent,"DesgarradoB",P(1.91f,.16f,1.92f),fit*Quaternion.Euler(11,22,17),Vector3.one*.75f,rust);
            if (entrance) {
                Add(parent,"ConductoFino",P(2.24f,2.39f,.28f),fit*Quaternion.Euler(-8,0,0),Vector3.one*.8f,dark);
                var bounce=new GameObject("Rebote tenue sobre la rotura");
                bounce.transform.SetParent(parent,false);
                bounce.transform.localPosition=P(.95f,2.44f,.83f);
                var light=bounce.AddComponent<Light>();
                light.type=LightType.Point; light.range=3.5f; light.intensity=1.28f;
                light.color=new Color(.94f,.76f,.50f); light.shadows=LightShadows.None;
            }
        } else if (layout==2) {
            Add(parent,"Colector",P(2.26f,1.86f,-.62f),fit,Vector3.one*.65f,trim);
            Add(parent,"Ramal",P(2.03f,2.10f,.43f),fit*Quaternion.Euler(-19,0,-21),Vector3.one*.78f,rust);
            Add(parent,"DesgarradoB",P(1.90f,1.55f,.98f),fit*Quaternion.Euler(40,-16,6),Vector3.one*.76f,rust);
        } else {
            Add(parent,"ConductoFino",P(2.25f,2.22f,-.81f),fit*Quaternion.Euler(0,0,77),Vector3.one*.90f,dark);
            Add(parent,"Ramal",P(2.18f,2.08f,.48f),fit*Quaternion.Euler(18,-11,12),Vector3.one*.75f,rust);
            Add(parent,"DesgarradoA",P(1.91f,1.59f,1.15f),fit*Quaternion.Euler(31,21,-10),Vector3.one*.75f,rust);
        }
    }

    void Add(Transform parent,string piece,Vector3 pos,Quaternion rot,Vector3 scale,Material mat) {
        if (!parts.TryGetValue(piece,out var asset)) {
            asset=Resources.Load<GameObject>("Sewer/Pipes/"+piece);
            parts.Add(piece,asset);
        }
        if (!asset) return;
        var go=Instantiate(asset,parent,false);
        go.name="Tuberia / "+piece;
        go.transform.SetLocalPositionAndRotation(pos,rot*Quaternion.Euler(90,0,0));
        go.transform.localScale=new Vector3(scale.x,scale.z,scale.y);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) {
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
        }
        foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled=false;
        ImportedCount++;
        PropCount++;
    }

    Material Metal(string texture,Color color) {
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        var mat=new Material(shader){name="Tuberias / "+texture};
        owned.Add(mat);
        mat.SetColor("_BaseColor",color);
        mat.SetTexture("_BaseMap",Resources.Load<Texture2D>("Sewer/Pipes/"+texture+"_DIF"));
        var normal=Resources.Load<Texture2D>("Sewer/Pipes/"+texture+"_NRM");
        if (normal) {
            mat.SetTexture("_BumpMap",normal); mat.SetFloat("_BumpScale",.8f);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Metallic",.25f);
        mat.SetFloat("_Smoothness",.41f);
        return mat;
    }

    void OnDestroy() {
        foreach(var item in owned)
            if (item) { if (Application.isPlaying) Destroy(item); else DestroyImmediate(item); }
    }
}
}
