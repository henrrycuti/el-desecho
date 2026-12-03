using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// A reference map, not a live radar: it pauses the game and never marks the creature.
public static class SceneMapPanel {
    static readonly Color ink = new(.08f,.12f,.11f,1);
    static readonly Color pathTint = new(.36f,.46f,.39f,1);
    static readonly Color waterTint = new(.23f,.42f,.46f,1);
    static readonly Color inkPlayer = new(.48f,1f,.59f,1);
    static readonly Color inkGoal = new(1f,.78f,.31f,1);

    public static Rect Button(Rect safe, float scale) =>
        new(safe.xMin + 20*scale, safe.yMin + 120*scale, 94*scale,42*scale);
    public static Rect Close(Rect safe, float scale) =>
        new(safe.xMax - 126*scale, safe.yMin + 18*scale,108*scale,44*scale);

    public static bool Pressed(Rect guiRect, bool allowMouse) {
        var touch = Touchscreen.current;
        if (TouchControls.Enabled && touch != null) {
            foreach (var finger in touch.touches)
                if (finger.press.wasPressedThisFrame && guiRect.Contains(ToGui(finger.position.ReadValue()))) return true;
        }
        var mouse = Mouse.current;
        return allowMouse && mouse != null && mouse.leftButton.wasPressedThisFrame && guiRect.Contains(ToGui(mouse.position.ReadValue()));
    }

    static Vector2 ToGui(Vector2 v) => new(v.x,Screen.height-v.y);
    public static Vector2 Project(Vector3 point, Vector3 origin, float unit, Vector2 mapOrigin, float scale) =>
        mapOrigin + new Vector2((point.x-origin.x)/unit,-(point.z-origin.z)/unit) * scale;
    public static float Fit(Rect view, int width, int height) =>
        Mathf.Min(view.width/Mathf.Max(1,width),view.height/Mathf.Max(1,height));

    public static Vector3? FindGoal(ObjectiveStep step, Vector3 position) {
        if (step == null) return null;
        if (ShowAntidoteStop(SceneManager.GetActiveScene().name,step)) {
            var source=Object.FindObjectsByType<Interactable>().FirstOrDefault(x=>x.eventId=="antidoto-recogido" && x.Available);
            if(source) return source.transform.position;
        }
        if (step.marker) return step.marker.position;
        if (string.IsNullOrWhiteSpace(step.completeOn)) return null;
        var items = Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None);
        var triggers = Object.FindObjectsByType<StoryTrigger>(FindObjectsSortMode.None);
        var candidates = items.Where(x=>x.eventId==step.completeOn && x.Available).Select(x=>x.transform)
            .Concat(triggers.Where(x=>x.eventId==step.completeOn).Select(x=>x.transform))
            .OrderBy(t=>(t.position-position).sqrMagnitude);
        var goal = candidates.FirstOrDefault();
        return goal ? goal.position : null;
    }

    public static Vector3[] StreetRoute() {
        var route = Object.FindAnyObjectByType<BotRoute>();
        return route && route.points != null ? route.points.Where(p=>p).Select(p=>p.position).ToArray() : new Vector3[0];
    }

    public static string Header(string scene) => scene switch {
        "P0_Calle" => "CALLE · ZONA DE CUARENTENA",
        "C1_Laboratorio" => "LABORATORIO 03",
        "C2_TresCaminos" => "ANTÍDOTO · RUTA POR LA ALCANTARILLA",
        "C3_Investigacion" => "ALCANTARILLA · VIGILANCIA",
        "C4_PuertaSalida" => "SECTOR DE MANTENIMIENTO",
        _ => "MAPA DEL SECTOR"
    };

    public static bool ShowAntidoteStop(string scene,ObjectiveStep step) =>
        scene=="C4_PuertaSalida" && step?.completeOn=="sector-seco" && !Equipment.Antidote;

    public static string Waypoint(string scene,string eventId) => eventId switch {
        "plano" => "Plano del cruce",
        "suministros" => "Sala de suministros",
        "adrenalina" when scene=="C2_TresCaminos" => "Revisar suministros",
        "vigilancia" => "Sala de pantallas",
        "conducto" => "Conducto hacia el siguiente sector",
        "cuerpo" => "Rastro junto a la compuerta",
        "fotos" or "foto" => "Evidencia",
        "antidoto-recogido" => "Antídoto",
        "puerta-reforzada" => "Compuerta reforzada",
        "puerta-pesada" => "Compuerta exterior",
        "final" => "Salida",
        _ => "Objetivo actual"
    };

    public static Vector2Int[] BuildRoute(CellGrid grid,Vector3 position,Vector3? target) {
        if(!grid || !target.HasValue) return System.Array.Empty<Vector2Int>();
        var start=grid.ToCell(position);
        var end=grid.ToCell(target.Value);
        if(!grid.Walkable(start,false) || !grid.Walkable(end,false)) return System.Array.Empty<Vector2Int>();
        var path=grid.Path(start,end,false);
        if(path.Count==0) return System.Array.Empty<Vector2Int>();
        path.Insert(0,start);
        return path.ToArray();
    }

    public static void DrawButton(Rect rect, float scale) {
        if (Event.current.type != EventType.Repaint) return;
        Ui.Fill(rect,new Color(.027f,.05f,.043f,.9f));
        Ui.Fill(new Rect(rect.x,rect.yMax-2*scale,rect.width,2*scale),inkPlayer);
        GUI.Label(rect,TouchControls.Enabled ? "MAPA" : "M · MAPA",Ui.Label(Mathf.RoundToInt(15*scale),TextAnchor.MiddleCenter,FontStyle.Bold));
    }

    public static void Draw(Rect safe, float scale, FirstPersonController player, ObjectiveStep step, Vector3? goal, Vector3[] street, Vector2Int[] route) {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -20;
        Ui.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.022f,.036f,.03f,.985f));
        float m = 18 * scale;
        var view = new Rect(safe.x+m,safe.y+76*scale,safe.width-2*m,safe.height-150*scale);
        if (view.width <= 0 || view.height <= 0) return;
        var header=Ui.Label(Mathf.RoundToInt(24*scale),TextAnchor.MiddleLeft,FontStyle.Bold);
        var scene=SceneManager.GetActiveScene().name;
        var label=ShowAntidoteStop(scene,step) ? "Antídoto · sala de pantallas" : Waypoint(scene,step?.completeOn);
        GUI.Label(new Rect(view.x,safe.y+17*scale,view.width-120*scale,42*scale),Header(scene),header);
        var close=Close(safe,scale);
        Ui.Fill(close,new Color(.2f,.29f,.24f,1));
        GUI.Label(close,"CERRAR",Ui.Label(Mathf.RoundToInt(16*scale),TextAnchor.MiddleCenter,FontStyle.Bold));
        Ui.Fill(view,ink);
        var grid=CellGrid.Instance;
        if (grid && grid.Width>0 && grid.Height>0 && grid.cellSize>0) DrawGrid(view,grid,player,goal,scale,route);
        else DrawStreet(view,player,goal,street,scale);
        var objective = string.IsNullOrEmpty(step?.objective) ? "Sin objetivo activo" : step.objective;
        GUI.Label(new Rect(view.x,view.yMax+4*scale,view.width,28*scale),objective,
            Ui.Label(Mathf.RoundToInt(15*scale),TextAnchor.MiddleCenter));
        var playerLegend = Ui.Label(Mathf.RoundToInt(15*scale),TextAnchor.MiddleRight);
        playerLegend.normal.textColor = inkPlayer;
        GUI.Label(new Rect(view.x,view.yMax+29*scale,view.width*.47f,26*scale),"ESTÁS AQUÍ",playerLegend);
        var goalLegend = Ui.Label(Mathf.RoundToInt(15*scale),TextAnchor.MiddleLeft);
        goalLegend.normal.textColor = inkGoal;
        GUI.Label(new Rect(view.x+view.width*.53f,view.yMax+29*scale,view.width*.47f,26*scale),goal.HasValue?label.ToUpperInvariant():"UBICACIÓN SIN MARCAR",goalLegend);
    }

    static void DrawGrid(Rect view,CellGrid grid,FirstPersonController player,Vector3? goal,float ui,Vector2Int[] route) {
        float cell=Fit(new Rect(0,0,view.width-16*ui,view.height-12*ui),grid.Width,grid.Height);
        if (cell <= 0) return;
        var origin=view.center-new Vector2((grid.Width-1)*cell,(grid.Height-1)*cell)*.5f;
        for (int y=0; y<grid.Height; y++) for (int x=0; x<grid.Width; x++) {
            char terrain=grid.At(new Vector2Int(x,y));
            if (terrain=='#') continue;
            var color = "~W".IndexOf(terrain)>=0?waterTint:pathTint;
            Ui.Fill(new Rect(origin.x+(x-.47f)*cell,origin.y+(y-.47f)*cell,cell*.94f,cell*.94f),color);
        }
        if(route!=null) for(int i=1;i<route.Length;i++) {
            var a=origin+new Vector2(route[i-1].x,route[i-1].y)*cell;
            var b=origin+new Vector2(route[i].x,route[i].y)*cell;
            Line(a,b,Mathf.Clamp(cell*.15f,1.5f*ui,4*ui),new Color(.97f,.77f,.34f,.72f));
        }
        if (goal.HasValue) Goal(Clamp(Project(goal.Value,grid.transform.position,grid.cellSize,origin,cell),view,ui*6),ui);
        var at=Clamp(Project(player.transform.position,grid.transform.position,grid.cellSize,origin,cell),view,ui*7);
        Player(at,player.transform.forward,ui);
    }

    static void DrawStreet(Rect view,FirstPersonController player,Vector3? goal,Vector3[] street,float ui) {
        if (street == null || street.Length < 2) {
            GUI.Label(view,"No hay un plano de este sector.",Ui.Label(Mathf.RoundToInt(17*ui),TextAnchor.MiddleCenter));
            return;
        }
        float minX=street.Min(p=>p.x)-8, maxX=street.Max(p=>p.x)+8;
        float minZ=street.Min(p=>p.z)-8, maxZ=street.Max(p=>p.z)+8;
        float k=Mathf.Min(view.width/(maxX-minX),view.height/(maxZ-minZ));
        var center=new Vector3((minX+maxX)*.5f,0,(minZ+maxZ)*.5f);
        for (int i=1;i<street.Length;i++)
            Line(Project(street[i-1],center,1,view.center,k),Project(street[i],center,1,view.center,k),Mathf.Max(2,2.5f*k),pathTint);
        if (goal.HasValue) Goal(Clamp(Project(goal.Value,center,1,view.center,k),view,ui*6),ui);
        Player(Clamp(Project(player.transform.position,center,1,view.center,k),view,ui*7),player.transform.forward,ui);
    }

    static Vector2 Clamp(Vector2 p,Rect view,float inset) =>
        new(Mathf.Clamp(p.x,view.xMin+inset,view.xMax-inset),Mathf.Clamp(p.y,view.yMin+inset,view.yMax-inset));
    static void Goal(Vector2 p,float s) {
        var old=GUI.matrix;
        GUIUtility.RotateAroundPivot(45,p);
        Ui.Fill(new Rect(p.x-5*s,p.y-5*s,10*s,10*s),inkGoal);
        GUI.matrix=old;
    }
    static void Player(Vector2 p,Vector3 forward,float s) {
        var heading = new Vector2(forward.x,-forward.z).normalized;
        if (heading.sqrMagnitude < .1f) heading=Vector2.down;
        var perpendicular=new Vector2(-heading.y,heading.x);
        var tip=p+heading*9*s;
        Line(p-heading*5*s-perpendicular*6*s,tip,3*s,inkPlayer);
        Line(p-heading*5*s+perpendicular*6*s,tip,3*s,inkPlayer);
        Line(p-heading*5*s-perpendicular*6*s,p-heading*5*s+perpendicular*6*s,3*s,inkPlayer);
    }
    static void Line(Vector2 from,Vector2 to,float width,Color color) {
        var delta=to-from;
        if (delta.sqrMagnitude<.01f) return;
        var old=GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,from);
        Ui.Fill(new Rect(from.x,from.y-width*.5f,delta.magnitude,width),color);
        GUI.matrix=old;
    }
}
}
