using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public static class ProgressionProps {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
    }

    static void OnScene(Scene scene, LoadSceneMode mode) {
        if (mode != LoadSceneMode.Single) return;
        var roots = scene.GetRootGameObjects();
        if (scene.name == "C1_Laboratorio") {
            InstallDeskGoggles(scene);
        } else if (scene.name == "C2_TresCaminos") {
            InstallEntryStones(scene);

        } else if (scene.name == "C3_Investigacion") {
            InstallAdrenalineModel(scene);
            foreach (var r in roots.SelectMany(x => x.GetComponentsInChildren<Renderer>(true)))
                if (r.name == "Frasco verde") r.enabled = false;
        } else if (scene.name == "C4_PuertaSalida") {
            InstallAntidoteAlcove(scene);
        }
    }

    // Real pickup and objective marker stay together; the removed GPS mesh is only legacy art.
    public static Interactable InstallDeskGoggles(Scene scene) {
        if (!scene.isLoaded || scene.name != "C1_Laboratorio") return null;
        var item = scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Interactable>(true))
            .FirstOrDefault(i=>i.eventId=="gps" && i.give=="gafas");
        if (!item || item.transform.Find("Visor binocular sobre el escritorio")) return item;

        var pedestal=item.transform.parent;
        var desk=pedestal ? pedestal.Find("Escritorio") : null;
        if(desk && desk.TryGetComponent<Renderer>(out var tabletop)) {
            var b=tabletop.bounds;
            // Existing security-office desk: on its clear right-hand side and toward the player.
            item.transform.position=new Vector3(b.center.x+b.extents.x*.39f,b.max.y+.061f,b.center.z-b.extents.z*.30f);
        }
        var visual=new GameObject("Visor binocular sobre el escritorio").transform;
        visual.SetParent(item.transform,false);
        visual.localRotation=Quaternion.Euler(0,-14,0);
        foreach(var child in item.GetComponentsInChildren<Renderer>(true)) child.enabled=false;
        if(item.TryGetComponent<BoxCollider>(out var target)) {
            target.center=new Vector3(0,.085f,0);
            target.size=new Vector3(.54f,.38f,.46f);
            // Reuse the original scene trigger and all its story flags.
        }
        if(TryAttachDeskGoggles(visual)) return item;
        var body=new Color(.19f,.24f,.198f);
        var rubber=new Color(.057f,.072f,.063f);
        var bezel=new Color(.28f,.33f,.27f);
        var optics=new Color(.30f,.57f,.45f);
        var strap=new Color(.17f,.16f,.129f);
        var lensAxis=Quaternion.Euler(90,0,0);
        void Part(PrimitiveType shape,Vector3 offset,Vector3 scale,Color color,Quaternion rot=default)
            => Prop(visual,shape,offset,scale,color,rot);
        Part(PrimitiveType.Cube,new Vector3(0,0,.009f),new Vector3(.283f,.105f,.121f),body);
        Part(PrimitiveType.Cube,new Vector3(0,.057f,-.003f),new Vector3(.153f,.020f,.067f),bezel);
        Part(PrimitiveType.Cube,new Vector3(0,.070f,-.009f),new Vector3(.075f,.004f,.020f),new Color(.61f,.50f,.21f));
        Part(PrimitiveType.Cube,new Vector3(0,-.036f,.092f),new Vector3(.276f,.040f,.070f),rubber);
        foreach(float side in new[]{-1f,1f}) {
            var x=.092f*side;
            Part(PrimitiveType.Cylinder,new Vector3(x,0,-.053f),new Vector3(.120f,.050f,.120f),body,lensAxis);
            Part(PrimitiveType.Cylinder,new Vector3(x,0,-.108f),new Vector3(.114f,.016f,.114f),bezel,lensAxis);
            Part(PrimitiveType.Cylinder,new Vector3(x,0,-.123f),new Vector3(.104f,.010f,.104f),rubber,lensAxis);
            Part(PrimitiveType.Cylinder,new Vector3(x,0,-.134f),new Vector3(.075f,.003f,.075f),optics,lensAxis);
            Part(PrimitiveType.Cylinder,new Vector3(x,-.007f,.079f),new Vector3(.089f,.022f,.089f),rubber,lensAxis);
            Part(PrimitiveType.Cube,new Vector3(side*.152f,-.029f,.064f),new Vector3(.045f,.027f,.043f),bezel);
            Part(PrimitiveType.Cube,new Vector3(side*.145f,-.046f,.130f),new Vector3(.035f,.020f,.112f),strap,Quaternion.Euler(0,12f*side,0));
        }
        Part(PrimitiveType.Cube,new Vector3(0,-.047f,.181f),new Vector3(.266f,.020f,.034f),strap);
        Part(PrimitiveType.Cube,new Vector3(.035f,-.034f,.182f),new Vector3(.049f,.016f,.037f),rubber);
        return item;
    }

    static Material deskGogglesMaterial;
    static bool TryAttachDeskGoggles(Transform visual) {
        const string root="Props/NightVision/";
        var prefab=Resources.Load<GameObject>(root+"AnPvs31A");
        var albedo=Resources.Load<Texture2D>(root+"AnPvs31A_Albedo");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if (!prefab || !albedo || !shader) return false;

        var model=Object.Instantiate(prefab,visual,false);
        model.name="AN/PVS-31A";
        var rs=model.GetComponentsInChildren<Renderer>(true);
        if(rs.Length==0) { model.SetActive(false); Object.Destroy(model); return false; }
        var local=new Bounds();
        bool first=true;
        foreach(var r in rs) {
            var rb=r.localBounds;
            for(int corner=0;corner<8;corner++) {
                var at=r.transform.TransformPoint(new Vector3(
                    (corner&1)==0?rb.min.x:rb.max.x,
                    (corner&2)==0?rb.min.y:rb.max.y,
                    (corner&4)==0?rb.min.z:rb.max.z));
                var p=visual.InverseTransformPoint(at);
                if(first) { local=new Bounds(p,Vector3.zero); first=false; } else local.Encapsulate(p);
            }
        }
        if(local.size.x<.001f) { model.SetActive(false); Object.Destroy(model); return false; }
        const float width=.31f;
        float factor=width/local.size.x;
        model.transform.localScale*=factor;
        model.transform.localPosition-=new Vector3(local.center.x,local.min.y,local.center.z)*factor;
        // Parent pickup is 61 mm above the desk. Seat the mesh 4 mm above the tabletop.
        model.transform.localPosition+=Vector3.down*.057f;
        if(!deskGogglesMaterial) {
            deskGogglesMaterial=new Material(shader){name="AN/PVS-31A / textura original"};
            deskGogglesMaterial.SetTexture("_BaseMap",albedo);
            deskGogglesMaterial.SetColor("_BaseColor",Color.white);
            deskGogglesMaterial.SetFloat("_Smoothness",.18f);
            deskGogglesMaterial.SetFloat("_Cull",0f);
            deskGogglesMaterial.SetFloat("_AlphaClip",1f);
            deskGogglesMaterial.SetFloat("_Cutoff",.05f);
            deskGogglesMaterial.EnableKeyword("_ALPHATEST_ON");
        }
        foreach(var r in rs)r.sharedMaterial=deskGogglesMaterial;
        foreach(var c in model.GetComponentsInChildren<Collider>(true))c.enabled=false;
        return true;
    }


    public static Interactable InstallAdrenalineModel(Scene scene) {
        if (!scene.isLoaded || scene.name != "C3_Investigacion") return null;
        var item = scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Interactable>(true))
            .FirstOrDefault(x=>x.give == "adrenalina");
        if (!item || item.transform.Find(AdrenalineSyringe.ModelName) || item.transform.Find("Modelo de herramienta")) return item;
        HideOldVisual(item.transform);
        if (!AdrenalineSyringe.TryAttach(item.transform)) {
            Prop(item.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.044f,.13f,.044f), new Color(.76f,.58f,.18f), Quaternion.Euler(0,0,90));
            Prop(item.transform, PrimitiveType.Cylinder, new Vector3(.17f,0,0), new Vector3(.009f,.045f,.009f), Color.gray, Quaternion.Euler(0,0,90));
        }
        return item;
    }

    public static Vector3 C4AntidotePosition(Transform arrival) => AntidoteAlcove.PickupPosition(arrival);

    public static Transform InstallAntidoteAlcove(Scene scene) {
        if (!scene.isLoaded || scene.name != "C4_PuertaSalida") return null;
        var roots = scene.GetRootGameObjects();
        var existing = roots.FirstOrDefault(x => x.name == AntidoteAlcove.RoomName);
        if (existing) return existing.transform;
        var spawn = roots.SelectMany(x => x.GetComponentsInChildren<SpawnPoint>(true)).FirstOrDefault(x => x.id == "llegada");
        if (!spawn) return null;
        var room = new GameObject(AntidoteAlcove.RoomName).transform;
        SceneManager.MoveGameObjectToScene(room.gameObject, scene);
        room.SetPositionAndRotation(AntidoteAlcove.Origin(spawn.transform), AntidoteAlcove.Facing(spawn.transform));
        AntidoteAlcove.Furnish(room);
        if (Equipment.Antidote) return room;

        var go = new GameObject("Antidoto de emergencia");
        go.transform.SetParent(room,false);
        go.transform.position = C4AntidotePosition(spawn.transform);
        var trigger = go.AddComponent<BoxCollider>();
        trigger.size = new Vector3(.52f,.40f,.53f);
        trigger.isTrigger = true;
        var pickup = go.AddComponent<Interactable>();
        pickup.prompt = "Recoger antidoto";
        pickup.eventId = "antidoto-recogido";
        pickup.onlyWhenObjective = false;
        pickup.give = "antidoto";
        pickup.hideOnUse = true;
        pickup.sayOnUse = "Antidoto equipado: detiene al bicho cinco segundos.";
        if (!AntidoteBottle.TryAttach(go.transform, go.transform.position.y - .19f)) {
            Prop(go.transform, PrimitiveType.Cylinder, Vector3.down * .06f, new Vector3(.12f,.13f,.12f), new Color(.18f,.42f,.81f));
            Prop(go.transform, PrimitiveType.Cylinder, Vector3.up * .10f, new Vector3(.08f,.038f,.08f), Color.gray);
        }
        var glow = go.AddComponent<Light>();
        glow.color = new Color(.28f,.58f,1f);
        glow.range = 1.15f;
        glow.intensity = .65f;
        glow.shadows = LightShadows.None;
        return room;
    }

    public static Interactable InstallEntryStones(Scene scene) {
        if (!scene.isLoaded || scene.name != "C2_TresCaminos" || Equipment.Stones > 0) return null;
        var roots = scene.GetRootGameObjects();
        var spawns = roots.SelectMany(x => x.GetComponentsInChildren<SpawnPoint>(true)).ToArray();
        var spawn = spawns.FirstOrDefault(x => x.id == "cruce")
            ?? spawns.FirstOrDefault(x => x.id == "escalera" || x.id == "llegada");
        if (!spawn) return null;
        var existing = roots.SelectMany(x => x.GetComponentsInChildren<Interactable>(true))
            .FirstOrDefault(x => x.eventId == "piedras" &&
                Vector3.SqrMagnitude(x.transform.position - spawn.transform.position) < 10f);
        if (existing) return existing;

        var spot = spawn.transform.position + spawn.transform.forward * 1.45f + spawn.transform.right * .72f;
        var floor = EntryStoneFloor(spot, spawn.transform.position.y - .05f, out var masonry);
        const float slabTop = .245f;
        var slab = new GameObject("Losa rota de la entrada");
        SceneManager.MoveGameObjectToScene(slab, scene);
        slab.transform.SetPositionAndRotation(floor, spawn.transform.rotation);
        BuildStoneSupport(slab, slabTop, masonry);
        var group = new GameObject("Piedras al salir del laboratorio");
        group.transform.SetParent(slab.transform, false);
        group.transform.localPosition = Vector3.up * slabTop;
        var box = group.AddComponent<BoxCollider>();
        box.center = new Vector3(0, .24f, 0);
        box.size = new Vector3(.66f, .48f, .66f);
        box.isTrigger = true;
        var item = group.AddComponent<Interactable>();
        item.prompt = "Recoger piedras";
        item.eventId = "piedras";
        item.give = "piedra,piedra,piedra";
        item.onlyWhenObjective = false;
        item.hideOnUse = true;
        item.sayOnUse = "Lanzalas lejos de ti para distraer al bicho.";
        var offsets = new[] { new Vector3(-.19f,0,-.07f), new Vector3(.02f,0,.12f), new Vector3(.20f,0,-.095f) };
        for (int i = 0; i < offsets.Length; i++) {
            var slot = new GameObject("Apoyo de piedra " + (i + 1)).transform;
            slot.SetParent(group.transform, false);
            slot.localPosition = offsets[i];
            slot.localRotation = Quaternion.Euler(0, i * 61f - 14f, 0);
            StoneVisual.Attach(slot, i, .15f - .013f * i, true);
        }
        return item;
    }

    static Vector3 EntryStoneFloor(Vector3 p, float fallback, out Material masonry) {
        var ray = new Vector3(p.x, fallback + .52f, p.z);
        float top = fallback - .015f;
        masonry = null;
        foreach (var hit in Physics.RaycastAll(ray, Vector3.down, 1.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) {
            if (hit.normal.y < .7f || hit.collider.GetComponentInParent<FirstPersonController>()) continue;
            if (hit.point.y < top) continue;
            top = hit.point.y;
            var render = hit.collider.GetComponent<Renderer>();
            if (render) masonry = render.sharedMaterial;
        }
        return new Vector3(p.x, Mathf.Max(top, fallback), p.z);
    }

    internal static void BuildStoneSupport(GameObject slab, float height, Material masonry) {
        // Broken slab: base continues below the visible water, but the flat bearing surface is dry.
        // Decoration only, so it cannot block the player's passage.
        var outline = new[] { new Vector2(-.42f,-.28f), new Vector2(-.44f,.12f),
            new Vector2(-.27f,.31f), new Vector2(.25f,.28f), new Vector2(.44f,.09f),
            new Vector2(.37f,-.21f), new Vector2(.02f,-.32f) };
        var points = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var indices = new System.Collections.Generic.List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) {
            int k = points.Count;
            points.AddRange(new[] {a,b,c,d});
            uvs.AddRange(new[] {new Vector2(0,0), new Vector2(.45f,0), new Vector2(.45f,.28f), new Vector2(0,.28f)});
            indices.AddRange(new[] {k,k+1,k+2,k,k+2,k+3});
        }
        int count = outline.Length;
        for (int i = 0; i < count; i++) {
            var a = outline[i]; var b = outline[(i+1)%count];
            var at = new Vector3(a.x*.90f,height,a.y*.90f);
            var bt = new Vector3(b.x*.90f,height,b.y*.90f);
            var edgeA = new Vector3(a.x,height-.04f,a.y);
            var edgeB = new Vector3(b.x,height-.04f,b.y);
            Quad(edgeA,edgeB,bt,at);
            Quad(new Vector3(a.x*.84f,-.025f,a.y*.84f),
                 new Vector3(b.x*.84f,-.025f,b.y*.84f),edgeB,edgeA);
            int k = points.Count;
            points.AddRange(new[] {new Vector3(0,height,0),at,bt});
            uvs.AddRange(new[] {new Vector2(.5f,.5f),a+new Vector2(.5f,.5f),b+new Vector2(.5f,.5f)});
            indices.AddRange(new[] {k,k+1,k+2});
        }
        var mesh = new Mesh { name = "Losa irregular de desmonte" };
        mesh.SetVertices(points);
        mesh.SetUVs(0,uvs);
        mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        slab.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = slab.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = masonry ? masonry : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor",new Color(.39f,.43f,.40f));
        tint.SetFloat("_Smoothness",.22f);
        renderer.SetPropertyBlock(tint);
    }

    static void HideOldVisual(Transform t) {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
    }

    static void Prop(Transform root, PrimitiveType type, Vector3 offset, Vector3 scale, Color color, Quaternion localRot = default) {
        var go = GameObject.CreatePrimitive(type);
        go.name = "Modelo de herramienta";
        go.transform.SetPositionAndRotation(root.position + root.rotation * offset,
            root.rotation * (localRot == default ? Quaternion.identity : localRot));
        go.transform.localScale = scale;
        go.transform.SetParent(root, true);
        if (go.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
        var target = go.GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        target.SetPropertyBlock(block);
    }
}
}
