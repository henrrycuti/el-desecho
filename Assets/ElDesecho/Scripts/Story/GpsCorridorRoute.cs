
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Routes run on the player walkable map and use scene colliders for real openings.
// Separate from monster movement: a traversable jump/duct is still a valid GPS route.
internal sealed class GpsCorridorRoute {
    static readonly Vector2Int[] Directions={Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down};
    struct Node { public Vector2Int cell; public Vector3 at; public char type; }
    readonly Dictionary<Vector2Int,int> indices=new();
    readonly List<Node> nodes=new();
    readonly List<int> backwards=new();
    readonly RaycastHit[] hits=new RaycastHit[40];
    readonly float[] cost;
    readonly int[] previous;
    readonly bool[] closed;
    readonly float cellSize;
    readonly Vector3 origin;
    readonly Scene scene;

    GpsCorridorRoute(Scene scene,CellGrid grid,Transform tunnels) {
        this.scene=scene;
        cellSize=grid ? grid.cellSize : 6f;
        origin=grid ? grid.transform.position : tunnels.position;
        if(grid) {
            foreach(var cell in grid.OpenCells(false)) Add(cell,grid.Center(cell),grid.At(cell));
        } else foreach(Transform cell in tunnels) {
            if(!cell.name.StartsWith("Celda ", System.StringComparison.Ordinal)) continue;
            var fields=cell.name.Substring(6).Split(',');
            if(fields.Length==2 && int.TryParse(fields[0],out var x) && int.TryParse(fields[1],out var y))
                Add(new Vector2Int(x,y),cell.position,'.');
        }
        cost=new float[nodes.Count]; previous=new int[nodes.Count]; closed=new bool[nodes.Count];
    }

    public static GpsCorridorRoute For(Scene scene) {
        if(!scene.isLoaded) return null;
        foreach(var root in scene.GetRootGameObjects()) {
            var grid=root.GetComponentInChildren<CellGrid>(true);
            if(grid && grid.Height>0) return new GpsCorridorRoute(scene,grid,null);
            if(scene.name=="P1_Alcantarilla") {
                var tunnels=root.transform.Find("Tuneles");
                if(tunnels) return new GpsCorridorRoute(scene,null,tunnels);
            }
        }
        return null;
    }

    void Add(Vector2Int cell,Vector3 at,char type) {
        if(indices.ContainsKey(cell)) return;
        indices.Add(cell,nodes.Count);
        nodes.Add(new Node{cell=cell,at=at,type=type});
    }
    Vector2Int Cell(Vector3 at) => new(Mathf.RoundToInt((at.x-origin.x)/cellSize),
        Mathf.RoundToInt((origin.z-at.z)/cellSize));
    Vector3 OnFloor(Vector3 v)=>new(v.x,origin.y,v.z);
    static float Distance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
    bool OpenLine(Vector3 a,Vector3 b) {
        float span=Distance(a,b);
        int count=Mathf.CeilToInt(span/(cellSize*.14f));
        for(int i=1;i<count;i++) if(!indices.ContainsKey(Cell(Vector3.Lerp(a,b,(float)i/count)))) return false;
        return true;
    }
    bool Clear(Vector3 a,Vector3 b,Transform target,bool jumping=false) {
        var from=OnFloor(a)+Vector3.up*(jumping ? 1.25f : .67f);
        var delta=OnFloor(b)-OnFloor(a);
        var length=delta.magnitude;
        // A door marker lives in its own slab. Guide to its approach, never past it.
        float trim=target ? .39f : .025f;
        if(length<=trim) return true;
        int count=scene.GetPhysicsScene().SphereCast(from,.25f,delta/length,hits,length-trim,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        if(count==hits.Length) return false;
        for(int i=0;i<count;i++) {
            var c=hits[i].collider;
            if(!c || c is CharacterController) continue;
            if(target && (c.transform==target || c.transform.IsChildOf(target))) continue;
            // Dynamic actor contacts are not an alternate maze layout.
            if(c.GetComponentInParent<CreatureBrain>() || c.GetComponentInParent<FirstPersonController>()) continue;
            return false;
        }
        return true;
    }
    bool Edge(Node a,Node b) => Clear(a.at,b.at,null) ||
        ((a.type=='j' || b.type=='j') && Clear(a.at,b.at,null,true));

    public bool Find(Vector3 from,Transform goal,out Vector3 next,out float distance) {
        next=default; distance=0;
        if(!goal || nodes.Count==0) return false;
        var to=OnFloor(goal.position);
        from=OnFloor(from);
        float direct=Distance(from,to);
        if(direct<=cellSize*2.45f && OpenLine(from,to) && Clear(from,to,goal)) {
            next=to; distance=direct;
            return true;
        }
        float limit=cellSize*1.53f;
        var cell=Cell(from);
        for(int i=0;i<nodes.Count;i++) {
            closed[i]=false;
            cost[i]=float.PositiveInfinity; previous[i]=-1;
            var n=nodes[i];
            float start=Distance(from,n.at);
            if(start<=limit && OpenLine(from,n.at) &&
                (Clear(from,n.at,null) || (n.cell==cell && start<.32f)))
                cost[i]=start;
        }
        int end=-1;
        float best=float.PositiveInfinity;
        while(true) {
            int head=-1; float score=best;
            for(int i=0;i<nodes.Count;i++) {
                if(closed[i]) continue;
                var f=cost[i]+Distance(nodes[i].at,to);
                if(f<score) { head=i; score=f; }
            }
            if(head<0) break;
            closed[head]=true;
            var node=nodes[head];
            float remainder=Distance(node.at,to);
            if(remainder<=limit && OpenLine(node.at,to) &&
                (Clear(node.at,to,goal) || (node.type=='j' && Clear(node.at,to,goal,true)))) {
                end=head; best=score;
            }
            foreach(var step in Directions) {
                if(!indices.TryGetValue(node.cell+step,out var j) || closed[j]) continue;
                var neighbor=nodes[j];
                float g=cost[head]+Distance(node.at,neighbor.at);
                if(g<cost[j] && Edge(node,neighbor)) { cost[j]=g; previous[j]=head; }
            }
        }
        if(end<0) return false;
        backwards.Clear();
        for(int i=end;i>=0;i=previous[i]) backwards.Add(i);
        next=to;
        distance=best;
        bool picked=false;
        for(int i=backwards.Count-1;i>=0;i--) {
            var node=nodes[backwards[i]];
            float leg=Distance(from,node.at);
            if(leg<.27f) continue;
            // Skip only stretches verified from the player's actual position. Stop at the turn.
            if(leg>cellSize*2.45f || !OpenLine(from,node.at) ||
               !(Clear(from,node.at,null) || (node.type=='j' && Clear(from,node.at,null,true)))) break;
            next=node.at;
            picked=true;
            distance=best-cost[backwards[i]]+leg;
        }
        if(!picked && Distance(from,to)>.36f && !(OpenLine(from,to) && Clear(from,to,goal))) return false;
        return true;
    }
}
}
