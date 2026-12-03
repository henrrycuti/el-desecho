using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
internal static class AntidoteAlcove {
    internal const string RoomName = "Sala de pantallas - suministros";
    internal const string ShelfName = "Compartimiento de suministros";
    const string EquipmentPath = "Lab03/Equipos/";
    const float ShelfY = 1.04f;
    static readonly Vector3 ShelfPosition = new Vector3(.65f, ShelfY, -.145f);

    internal static Quaternion Facing(Transform arrival) {
        return Quaternion.LookRotation(Vector3.ProjectOnPlane(arrival.right, Vector3.up), Vector3.up);
    }
    internal static Vector3 Origin(Transform arrival) {
        return arrival.position + arrival.forward * .9f - arrival.right * 1.86f - Vector3.up * .05f;
    }
    internal static Vector3 PickupPosition(Transform arrival) {
        return Origin(arrival) + Facing(arrival) * (ShelfPosition + Vector3.up * .19f);
    }

    internal static void Furnish(Transform room) {
        var steel = new Color(.23f,.29f,.30f);
        var edge = new Color(.37f,.42f,.42f);
        var dark = new Color(.11f,.145f,.16f);
        var amber = new Color(.73f,.43f,.11f);

        // A recessed bench, centred in the wall-side strip, not in either passage lane.
        Panel(room, "Mesa de consolas", new Vector3(0,.855f,0), new Vector3(2.46f,.09f,.71f), edge, true);
        foreach (float x in new[] {-1.10f,1.10f}) {
            foreach (float z in new[] {-.25f,.25f})
                Panel(room, "Pata de acero", new Vector3(x,.405f,z), new Vector3(.085f,.81f,.085f), steel);
            Panel(room, "Travesano", new Vector3(x,.27f,0), new Vector3(.06f,.06f,.55f), dark);
        }
        Panel(room, "Placa de cables", new Vector3(0,.58f,-.31f), new Vector3(2.3f,.36f,.065f), dark);
        Panel(room, "Panel de circuitos", new Vector3(-.39f,1.29f,-.39f), new Vector3(1.48f,.65f,.075f), dark);
        Monitor(room,-.83f,3f,true);
        Monitor(room,-.19f,-6f,false);
        Panel(room,"Interfaz de terminal",new Vector3(-.53f,.92f,.22f),new Vector3(.45f,.036f,.16f),dark);
        for(int i=0;i<5;i++)
            Panel(room,"Tecla de consola",new Vector3(-.70f+i*.075f,.944f,.23f),new Vector3(.052f,.013f,.065f), i==3 ? amber : edge);

        var caseT = new GameObject(ShelfName).transform;
        caseT.SetParent(room,false);
        caseT.localPosition = ShelfPosition;
        foreach (float x in new[]{-.25f,.25f})
            Panel(caseT,"Pie del compartimiento",new Vector3(x,-.095f,0),new Vector3(.055f,.09f,.28f),steel);
        Panel(caseT,"Bandeja de muestras",new Vector3(0,-.025f,0),new Vector3(.62f,.05f,.39f),edge,true);
        Panel(caseT,"Borde delantero",new Vector3(0,-.019f,.196f),new Vector3(.62f,.022f,.03f),amber);
        Panel(caseT,"Bastidor posterior",new Vector3(0,.25f,-.18f),new Vector3(.62f,.56f,.045f),dark);
        Panel(caseT,"Tapa superior",new Vector3(0,.544f,0),new Vector3(.68f,.055f,.42f),edge);
        foreach(float side in new[]{-.325f,.325f})
            Panel(caseT,"Marco del compartimiento",new Vector3(side,.25f,0),new Vector3(.055f,.55f,.405f),steel);
        Panel(caseT,"Indicador del compartimiento",new Vector3(0,.555f,.22f),new Vector3(.16f,.018f,.018f),amber);

        var lamp = new GameObject("Baliza de revision").AddComponent<Light>();
        lamp.transform.SetParent(room,false);
        lamp.transform.localPosition = new Vector3(0,1.82f,.24f);
        lamp.color = new Color(.76f,.86f,.96f);
        lamp.range = 2.85f;
        lamp.intensity = 1.45f;
        lamp.shadows = LightShadows.None;
    }

    static void Monitor(Transform room, float x, float yaw, bool powered) {
        var root = new GameObject(powered?"Pantalla de vigilancia activa":"Pantalla de vigilancia apagada").transform;
        root.SetParent(room,false);
        root.localPosition = new Vector3(x,.76f,-.135f);
        root.localRotation = Quaternion.Euler(0,180+yaw,0);
        var shell = Resources.Load<Mesh>(EquipmentPath+"CRT_Monitor");
        var screen = Resources.Load<Mesh>(EquipmentPath+"CRT_Pantalla");
        if(!shell || !screen) return;
        MeshPart(root,"Carcasa del monitor",shell,new Color(.62f,.66f,.64f),Resources.Load<Texture2D>(EquipmentPath+"CRT_Monitor"),Color.black);
        MeshPart(root,"Vidrio CRT",screen,powered?new Color(.055f,.20f,.19f):new Color(.033f,.048f,.05f),null,
            powered?new Color(.025f,.23f,.25f):Color.black);
        if(powered) for(int i=0;i<4;i++)
            Panel(root,"Lectura de senal",new Vector3(-.075f,.395f-i*.031f,-.119f),
                new Vector3(.112f-i*.015f,.006f,.003f),new Color(.32f,.72f,.65f));
    }

    static void MeshPart(Transform root, string name, Mesh mesh, Color tint, Texture2D texture, Color glow) {
        var obj = new GameObject(name);
        obj.transform.SetParent(root,false);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r = obj.AddComponent<MeshRenderer>();
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader) {
            var m=new Material(shader){name=name};
            obj.AddComponent<AlcoveMaterialLifetime>().owned=m;
            m.SetColor("_BaseColor",tint);
            m.SetFloat("_Smoothness",.47f);
            if(texture) m.SetTexture("_BaseMap",texture);
            if(glow.maxColorComponent > .001f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor",glow); }
            r.sharedMaterial=m;
        }
        r.shadowCastingMode=ShadowCastingMode.Off;
    }

    static void Panel(Transform parent,string title,Vector3 position,Vector3 size,Color tint,bool solid=false) {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name=title;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=position;
        go.transform.localScale=size;
        go.GetComponent<Collider>().enabled=solid;
        var r=go.GetComponent<Renderer>();
        var mb=new MaterialPropertyBlock();
        mb.SetColor("_BaseColor",tint);
        mb.SetColor("_Color",tint);
        r.SetPropertyBlock(mb);
    }
}
}
