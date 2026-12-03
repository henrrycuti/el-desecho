using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
public sealed class CaptureAvatar : MonoBehaviour {
    const string Path = "Characters/JournalistAvatar/";
    Material owned, stain, dropsMaterial;
    Mesh stainMesh;
    Bounds bodyBounds;
    public Bounds BodyBounds => bodyBounds;

    static readonly RaycastHit[] NearHits = new RaycastHit[32];

    public static CaptureAvatar Put(Vector3 at, Vector3 faceDirection, Transform actor, Transform creature) {
        var prefab = Resources.Load<GameObject>(Path + "MikeAlgerFallen");
        var atlas = Resources.Load<Texture2D>(Path + "MikeAlger_Albedo");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) return null;

        faceDirection.y = 0;
        if (faceDirection.sqrMagnitude < .001f) faceDirection = Vector3.forward;
        var root = new GameObject("Periodista caido");
        root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(faceDirection) * Quaternion.Euler(0,-24,0));
        var avatar = root.AddComponent<CaptureAvatar>();
        var tripo=TripoJournalist.Mount(root.transform,null,0);
        if (!tripo && (!prefab || !atlas)) {
            if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
            return null;
        }
        var art=tripo ? tripo.gameObject : Instantiate(prefab,root.transform,false);
        var renderers = art.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) {
            if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
            return null;
        }
        if(!tripo) { avatar.owned = new Material(shader) { name = "Periodista / atlas original" };
        avatar.owned.SetTexture("_BaseMap", atlas);
        avatar.owned.SetColor("_BaseColor", new Color(.91f,.91f,.92f));
        avatar.owned.SetFloat("_Smoothness", .21f);
        foreach (var r in renderers) {
            r.sharedMaterial = avatar.owned;
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        }
        float lowest = tripo ? tripo.MeshBounds().min.y : renderers[0].bounds.min.y;
        if(!tripo) foreach (var r in renderers) lowest = Mathf.Min(lowest, r.bounds.min.y);
        float ground = at.y;
        if (avatar.FloorPoint(at,actor,creature,out var hit)) ground=hit.point.y;
        root.transform.position += Vector3.up * (ground - lowest + .018f);
        if(tripo) avatar.bodyBounds=tripo.MeshBounds();
        else {
            avatar.bodyBounds=renderers[0].bounds;
            foreach (var r in renderers) avatar.bodyBounds.Encapsulate(r.bounds);
        }
        avatar.InstallFloorStain(new Vector3(at.x,ground,at.z),actor,creature,shader);
        return avatar;
    }

    bool FloorPoint(Vector3 at, Transform actor, Transform creature, out RaycastHit floor) {
        var count = Physics.RaycastNonAlloc(at + Vector3.up*.55f, Vector3.down, NearHits, 1.65f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        floor = default;
        for (int i = 0; i < count; i++) {
            var hit = NearHits[i];
            if (Own(hit.transform,actor) || Own(hit.transform,creature) || hit.normal.y < .50f || hit.distance >= nearest)
                continue;
            nearest = hit.distance;
            floor = hit;
        }
        return floor.collider;
    }

    void InstallFloorStain(Vector3 body, Transform actor, Transform creature, Shader shader) {
        // The source avatar's head faces opposite this root's forward axis.
        // A small amount of dark red liquid sits on the floor beside the shoulder, not on the body.
        // If a wall or a raised prop cuts that patch, try the opposite side of the shoulder.
        var shoulder = body - transform.forward*.53f;
        var waterSurfaces = new List<Bounds>();
        // Match the same renderer names and bounds used by SewerWaterFx. No additional
        // collider is needed, and this also works in editor captures before sceneLoaded.
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<Renderer>(false))
                if (candidate.enabled && (candidate.name=="Agua" || candidate.name=="Agua profunda")) {
                    var b = candidate.bounds;
                    if (Mathf.Abs(b.max.y-body.y)<.70f && b.SqrDistance(body)<4f)
                        waterSurfaces.Add(b);
                }
        foreach (float side in new[] {.31f,-.34f,.09f})
            if (TryInstallFloorStain(shoulder+transform.right*side, body.y, actor, creature, shader,waterSurfaces)) break;
    }

    static bool WaterAt(Vector3 target, float floorY, List<Bounds> surfaces, out float height) {
        height = floorY;
        foreach (var b in surfaces)
            if (b.max.y>height+.004f && target.x>=b.min.x && target.x<=b.max.x && target.z>=b.min.z && target.z<=b.max.z)
                height=b.max.y;
        return height>floorY+.004f;
    }

    bool TryInstallFloorStain(Vector3 stainOrigin, float level, Transform actor, Transform creature, Shader shader,List<Bounds> waterSurfaces) {
        if (!FloorPoint(stainOrigin, actor, creature, out var floor) || Mathf.Abs(floor.point.y-level)>.20f)
            return false;

        var place = floor.point;
        bool wet = WaterAt(place,place.y,waterSurfaces,out float surface);
        place.y = surface;
        var normal = wet ? Vector3.up : floor.normal;
        var puddle = new GameObject("Rastro oscuro de la captura");
        puddle.transform.SetParent(transform, false);
        puddle.transform.SetPositionAndRotation(place + Vector3.up*.013f,
            Quaternion.FromToRotation(Vector3.up,normal)*transform.rotation);
        var points = new List<Vector3>();
        var core = new List<int>();
        var drops = new List<int>();
        bool AddPatch(float x, float z, float sx, float sz, int sides, float seed, List<int> triangles) {
            int first = points.Count;
            var patch = new Vector3[sides+1];
            for (int step = -1; step < sides; step++) {
                float a = step<0 ? 0f : step*Mathf.PI*2f/sides;
                float rough = step<0 ? 0f : 1f + .15f*Mathf.Sin(3*a+seed) + .11f*Mathf.Cos(5*a+seed) + .06f*Mathf.Sin(9*a);
                Vector3 guess = puddle.transform.TransformPoint(new Vector3(x+sx*Mathf.Cos(a)*rough,0,z+sz*Mathf.Sin(a)*rough));
                if (!FloorPoint(guess,actor,creature,out var sample)) return false;
                bool sampleWet = WaterAt(guess,sample.point.y,waterSurfaces,out float sampleHeight);
                if (sampleWet!=wet || Mathf.Abs(sampleHeight-surface)>.07f ||
                    (!wet && Vector3.Dot(normal,sample.normal)<.9f)) return false;
                var patchPoint = sample.point;
                patchPoint.y = sampleHeight + .013f;
                patch[step+1] = puddle.transform.InverseTransformPoint(patchPoint);
            }
            points.AddRange(patch);
            for (int i=0;i<sides;i++) {
                triangles.Add(first);
                triangles.Add(first+1+((i+1)%sides));
                triangles.Add(first+1+i);
            }
            return true;
        }
        if (!AddPatch(0,0,.31f,.27f,56,1.5f,core)) {
            if(Application.isPlaying) Destroy(puddle); else DestroyImmediate(puddle);
            return false;
        }
        AddPatch(.31f,-.22f,.043f,.065f,14,3.4f,drops);
        AddPatch(.38f,-.12f,.024f,.029f,12,1.2f,drops);
        AddPatch(.27f,.26f,.039f,.054f,14,2.4f,drops);
        AddPatch(-.06f,-.35f,.018f,.026f,12,3.2f,drops);
        stainMesh = new Mesh { name = "Rastro de liquido sobre suelo" };
        stainMesh.SetVertices(points);
        stainMesh.subMeshCount=2;
        stainMesh.SetTriangles(core,0);
        stainMesh.SetTriangles(drops,1);
        stainMesh.RecalculateNormals();
        var filter = puddle.AddComponent<MeshFilter>();
        filter.sharedMesh=stainMesh;
        var renderer = puddle.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.sharedMaterials=new[] {
            stain = Liquid(shader,"Rojo oscuro humedo",new Color(.25f,.017f,.019f),.76f,wet),
            dropsMaterial = Liquid(shader,"Gotas rojo oscuro",new Color(.17f,.012f,.016f),.72f,wet)
        };
        return true;
    }

    static Material Liquid(Shader shader, string name, Color tint, float smoothness, bool wet) {
        var m = new Material(shader) { name=name };
        m.SetColor("_BaseColor",tint);
        m.SetFloat("_Smoothness",smoothness);
        m.SetFloat("_Metallic",.07f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor",wet ? new Color(.077f,.0055f,.009f) : new Color(.036f,.0025f,.004f));
        return m;
    }


    static bool Own(Transform value, Transform group) =>
        group && (value == group || value.IsChildOf(group));

    static float FreeDistance(Vector3 aim, Vector3 wanted, Transform actor, Transform creature) {
        Vector3 offset = wanted - aim;
        float total = offset.magnitude;
        if (total <= .001f) return 0f;
        var count = Physics.SphereCastNonAlloc(aim, .14f, offset / total, NearHits, total,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float free = total;
        for (int i = 0; i < count; i++) {
            var hit = NearHits[i];
            if (Own(hit.transform, actor) || Own(hit.transform, creature)) continue;
            free = Mathf.Min(free, Mathf.Max(.05f, hit.distance - .11f));
        }
        // A full buffer may hide a closer collider.
        return count == NearHits.Length ? .05f : free;
    }

    // Frame the actual posed avatar, not the player's original standing position.
    // The limbs may extend most of their length to one side of the old camera target.
    public Vector3 FrameFullBody(Camera camera, Vector3 creatureFacing, Transform actor,
        Transform creature, out Vector3 aim, out float fov) {
        var bounds=bodyBounds;
        aim=bounds.center;
        float aspect=camera ? Mathf.Max(.5f,camera.aspect) : 16f/9f;
        float nominalFov=camera ? camera.fieldOfView : 68f;
        float near=camera ? camera.nearClipPlane+.02f : .05f;
        var facing=Vector3.ProjectOnPlane(creatureFacing,Vector3.up).normalized;
        if(facing.sqrMagnitude<.001f)facing=transform.forward;
        var side=Vector3.Cross(Vector3.up,facing);
        var longAxis=transform.forward;
        var ext=bounds.extents+Vector3.one*.045f;
        var corners=new Vector3[8];
        for(int i=0;i<8;i++)corners[i]=new Vector3((i&1)==0?-ext.x:ext.x,(i&2)==0?-ext.y:ext.y,(i&4)==0?-ext.z:ext.z);
        Vector3 best=aim+Vector3.up*.5f;
        float bestScore=float.PositiveInfinity;
        fov=nominalFov;
        var angles=new[]{
            Vector3.up*1.38f-facing*.36f+side*.52f,
            Vector3.up*1.38f-facing*.36f-side*.52f,
            Vector3.up*1.16f-facing*.80f,
            Vector3.up*1.50f-facing*.08f,
            Vector3.up*1.12f+facing*.71f+side*.32f,
            Vector3.up*1.12f+facing*.71f-side*.32f,
            Vector3.up*1.05f+side,Vector3.up*1.05f-side
        };
        for(int i=0;i<angles.Length;i++){
            var ray=angles[i].normalized;
            float distance=FreeDistance(aim,aim+ray*2.70f,actor,creature);
            if(distance<.3f)continue;
            Vector3 eye=aim+ray*distance;
            var inv=Quaternion.Inverse(Quaternion.LookRotation(-ray,Vector3.up));
            float need=0;
            foreach(var corner in corners){
                var p=inv*(aim+corner-eye);
                if(p.z<=near){need=float.PositiveInfinity;break;}
                need=Mathf.Max(need,Mathf.Max(Mathf.Abs(p.y),Mathf.Abs(p.x)/aspect)/(p.z*.83f));
            }
            if(float.IsInfinity(need))continue;
            float required=2f*Mathf.Atan(need)*Mathf.Rad2Deg;
            // In a tight corridor prefer a clear overhead shoulder-to-boots view.
            // World obstruction is tested separately from framing the bounding box.
            float reach=Mathf.Abs(longAxis.x)*ext.x+Mathf.Abs(longAxis.z)*ext.z;
            int hidden=0;
            foreach(float sign in new[]{-1f,0f,1f}){
                var sample=aim+longAxis*(reach*.73f*sign);
                var delta=sample-eye;
                int count=Physics.RaycastNonAlloc(eye,delta.normalized,NearHits,delta.magnitude,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int j=0;j<count;j++){
                    if(Own(NearHits[j].transform,actor))continue;
                    hidden++;
                    break;
                }
            }
            float score=hidden*100f+Mathf.Max(0,required-nominalFov)*2f+i*.92f-distance;
            if(score>=bestScore)continue;
            bestScore=score;
            best=eye;
            fov=Mathf.Clamp(Mathf.Max(nominalFov,required),nominalFov,106f);
        }
        return best;
    }

    public static Vector3 CameraEnd(Vector3 body, Vector3 creatureFacing, Transform playerGroup, Transform creatureGroup) {
        Vector3 facing = Vector3.ProjectOnPlane(creatureFacing, Vector3.up).normalized;
        if (facing.sqrMagnitude < .001f) facing = Vector3.forward;
        var side = Vector3.Cross(Vector3.up, facing);
        var aim = body + facing * .25f + Vector3.up * .54f;
        Vector3 best = aim + Vector3.up*.2f;
        float longest = 0f;
        foreach (var delta in new[] {
            -facing*1.55f + side*1.1f + Vector3.up*1.25f,
            -facing*1.55f - side*1.1f + Vector3.up*1.25f,
            -facing*1.9f + Vector3.up*1.42f,
            side*1.35f + Vector3.up*1.65f,
            -side*1.35f + Vector3.up*1.65f,
            Vector3.up*2.1f }) {
            float distance = FreeDistance(aim, aim+delta, playerGroup, creatureGroup);
            if (distance <= longest) continue;
            longest = distance;
            best = aim + delta.normalized*distance;
        }
        return best;
    }

    public static Vector3 ConstrainCamera(Vector3 aim, Vector3 wished, Transform playerGroup, Transform creatureGroup) {
        var offset = wished-aim;
        if (offset.sqrMagnitude <= .0001f) return wished;
        return aim + offset.normalized * FreeDistance(aim, wished, playerGroup, creatureGroup);
    }

    void OnDestroy() {
        Clean(owned);
        Clean(stain);
        Clean(dropsMaterial);
        Clean(stainMesh);
    }
    static void Clean(Object source) {
        if (!source) return;
        if (Application.isPlaying) Destroy(source); else DestroyImmediate(source);
    }
}
}
