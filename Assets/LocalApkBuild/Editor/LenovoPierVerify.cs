using System;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using ElDesecho;
public static class LenovoPierVerify {
    static bool Cast(Vector3 p, Vector3 d, float length, out RaycastHit hit) =>
        Physics.CapsuleCast(p + Vector3.up * .68f, p + Vector3.up * 1.40f, .26f, d, out hit, length, ~0, QueryTriggerInteraction.Ignore);
    public static void Run() {
        var scene=EditorSceneManager.OpenScene("Assets/ElDesecho/Scenes/C3_Investigacion.unity");
        var nodes=scene.GetRootGameObjects().Select(o=>o.transform.Find("Alcantarilla")).FirstOrDefault(t=>t);
        var cells=nodes.Cast<Transform>().Where(t=>t.name.StartsWith("Celda ")).ToArray();
        var probes=(from a in cells from b in cells
                    where Mathf.Abs(Vector3.Distance(a.position,b.position)-6f)<.03f
                    let d=(b.position-a.position).normalized
                    let across=Vector3.Cross(Vector3.up,d)
                    from offset in new[]{0f,.40f,-.40f,1.25f,-1.25f,1.90f,-1.90f,2.30f,-2.30f}
                    select (a.name,b.name,start:a.position+across*offset,d,offset)).ToArray();
        Physics.SyncTransforms();
        var clear=probes.Where(x=>!Cast(x.start,x.d,5.95f,out _)).ToArray();
        var count=SewerPierCollision.Install(scene);
        Physics.SyncTransforms();
        int centerOpen=0,centerLost=0,sideStop=0;
        foreach(var x in clear) {
            bool center=Mathf.Abs(x.offset)<.5f;
            if(center)centerOpen++;
            if(!Cast(x.start,x.d,5.95f,out var h))continue;
            if(center){ if(centerLost++<16)Debug.Log($"MACHON_PASS_LOST {x.Item1}->{x.Item2} offset {x.offset}: {h.collider.name}: {h.point}"); }
            else if(h.collider is MeshCollider) { if(sideStop++<10)Debug.Log($"MACHON_SIDE_STOP {x.Item1}->{x.Item2} offset {x.offset}: {h.point}"); }
        }
        Debug.Log($"MACHON_RESULT colliders={count} centrePreviouslyOpen={centerOpen} centreLost={centerLost} meshSideStops={sideStop} repeated={SewerPierCollision.Install(scene)}");
        if(count==0 || centerOpen==0 || centerLost!=0 || sideStop==0) throw new InvalidOperationException("Machones o rutas sin validar");
    }
}
