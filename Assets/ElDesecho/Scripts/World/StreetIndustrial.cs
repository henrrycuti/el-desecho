using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
sealed class StreetIndustrial {
    const string Root="Street/Industrial/";
    readonly StreetCinematic owner;
    readonly Shader shader;
    readonly Dictionary<string,Material> materials=new();
    readonly System.Random rng=new(61293);
    readonly Transform parent;

    public StreetIndustrial(StreetCinematic owner,Shader shader) {
        this.owner=owner; this.shader=shader;
        parent=new GameObject("Distrito industrial anegado").transform;
        parent.SetParent(owner.transform,false);
    }

    public bool Facade(string key,float x,float width,float height,float side,float yaw) {
        var model=Load(key);
        if(!model) return false;
        model.localRotation=Quaternion.Euler(0,yaw,0);
        var b=LocalBounds(model);
        if(b.size.x<.01f || b.size.y<.01f || b.size.z<.01f) {
            model.gameObject.SetActive(false);
            return false;
        }
        // Uniform scale, no stretched doors or bricks. Keep the nearest edge off the sidewalk.
        float scale=width/b.size.x;
        model.localScale=Vector3.one*scale;
        float face=side*6.67f;
        model.localPosition=new Vector3(x-b.center.x*scale,.18f-b.min.y*scale,
            face-(side>0?b.min.z:b.max.z)*scale);
        ClearServiceLane(model);
        // The intended height is used as a safety gate, especially for future replacement meshes.
        if(b.size.y*scale>height*1.35f) {
            model.gameObject.SetActive(false); return false;
        }
        return true;
    }


    public void ExpandDistrict() {
        var sites=new[]{
            // Rooflines first, viewed from the playable street.
            ("Antenna", 17f,-10.9f,21.8f,18f),
            ("WaterTower",30f,11.45f,22.3f,20f),
            ("Crane",42f,-14f,13.4f,90f),
            ("TankA",39f,16f,10f,15f),
            ("TankB",33f,-18f,13.6f,35f),
            ("Silo",45f,20f,17f,0f),
            ("TankRing",39f,-22f,6.2f,0f),
            ("Station",35.5f,-17.9f,3.7f,12f),
            ("Gatehouse",34.5f,15.45f,4.2f,180f),
            // Exterior loading yard and second/third rows. No additional playable interiors.
            ("Terminal",-19f,24f,9.2f,180f),
            ("Duplex",-34f,-21f,10.0f,0f),
            ("WarehouseB",-14f,-23f,11f,180f),
            ("ServiceBlock",-24.7f,18f,4.9f,0f),
            ("MiniWarehouse",-8f,18f,4.15f,0f),
            ("Trailer",21f,-19.6f,3.75f,-9f),
            ("Hangar",15f,38f,11.2f,90f),
            ("WarehouseC",-8f,45f,11.1f,90f),
            ("Foundry",6f,-36f,18f,90f),
            ("PlantA",42f,39.5f,19.3f,90f),
            ("PlantB",63f,-11.5f,12.5f,0f),
            ("PowerPlant",73f,14.5f,43f,0f),
            ("RailShed",50f,-31.5f,8.5f,0f),
            ("StructureA",48f,22f,12.5f,-90f),
            ("StructureB",26f,-26f,11f,180f),
            ("TankD",28f,-21f,10.5f,42f),
            ("TankE",34f,21f,12.8f,0f)
        };
        foreach(var (key,x,z,height,yaw) in sites) {
            var asset=Load(key);
            if(!asset) continue;
            asset.localRotation=Quaternion.Euler(0,yaw,0);
            var b=LocalBounds(asset);
            if(b.size.y<.01f) { asset.gameObject.SetActive(false); continue; }
            float scale=height/b.size.y;
            asset.localScale=Vector3.one*scale;
            asset.localPosition=new Vector3(x-b.center.x*scale,-b.min.y*scale,z-b.center.z*scale);
            ClearServiceLane(asset);
            if(key=="Antenna") {
                var markerShader=Resources.Load<Shader>("Street/Weathering");
                if(markerShader) {
                    var marker=owner.Keep(new Material(markerShader) {name="Baliza tenue de la antena"});
                    marker.SetTexture("_BaseMap",Texture2D.whiteTexture);
                    marker.SetColor("_Tint",new Color(.92f,.23f,.095f,.92f));
                    var mark=new StreetCinematic.Batch();
                    mark.Pipe(new[]{new Vector3(x,height-.58f,z),new Vector3(x,height-.46f,z)},new[]{.13f,.10f},8);
                    var g=new GameObject("Baliza / antena"); g.transform.SetParent(parent,false);
                    g.AddComponent<MeshFilter>().sharedMesh=owner.Keep(mark.Make());
                    g.AddComponent<MeshRenderer>().sharedMaterial=marker;
                }
            }
        }
    }

    public void Tree(Vector3 ground,float height,float yaw) {
        var model=Load("DeadTree");
        if(!model) return;
        model.localRotation=Quaternion.Euler(0,yaw,0);
        var b=LocalBounds(model);
        if(b.size.y<.01f) { model.gameObject.SetActive(false); return; }
        // Blender export places the trunk base on the pivot.
        var stem=Vector3.zero;
        var scale=height/b.size.y;
        model.localScale=Vector3.one*scale;
        model.localPosition=ground-new Vector3(stem.x,b.min.y,stem.z)*scale-Vector3.up*.24f;
        var collider=new GameObject("Tronco / Colision");
        collider.transform.SetParent(owner.transform,false);
        collider.transform.localPosition=ground;
        var cap=collider.AddComponent<CapsuleCollider>();
        cap.height=height*.60f; cap.center=Vector3.up*(cap.height*.5f); cap.radius=.13f;
    }


    public void OvergrownRoots(Vector3 root,StreetCinematic.Batch soil,StreetCinematic.Batch rubble,
        StreetCinematic.Batch grass,StreetCinematic.Batch straw) {
        // Trees broke through the paving beside the old buildings. Keep the open sidewalk edge clear.
        float sign=Mathf.Sign(root.z);
        var patch=root+Vector3.forward*(-sign*.15f);
        const int sides=23;
        var peak=patch+Vector3.up*.22f;
        var ring=new Vector3[sides];
        for(int i=0;i<sides;i++){
            float a=i*2*Mathf.PI/sides,r=.82f+Rand()*.20f;
            ring[i]=patch+new Vector3(Mathf.Cos(a)*1.36f*r,.007f,Mathf.Sin(a)*.61f*r);
        }
        for(int i=0;i<sides;i++) soil.Triangle(peak,ring[(i+1)%sides],ring[i]);

        for(int i=0;i<19;i++){
            float a=Rand()*2*Mathf.PI,s=.55f+Rand()*.47f;
            var p=patch+new Vector3(Mathf.Cos(a)*1.31f*s,.028f+Rand()*.035f,Mathf.Sin(a)*.56f*s);
            float w=.055f+Rand()*.145f,h=.018f+Rand()*.053f;
            var summit=p+new Vector3((Rand()-.5f)*w,h,(Rand()-.5f)*w);
            var edges=new Vector3[7];
            for(int j=0;j<edges.Length;j++){
                float t=j*2*Mathf.PI/edges.Length;
                edges[j]=p+new Vector3(Mathf.Cos(t)*w*(.64f+Rand()*.36f),-.019f,Mathf.Sin(t)*w*.70f);
            }
            for(int j=0;j<edges.Length;j++) rubble.Triangle(summit,edges[(j+1)%edges.Length],edges[j]);
        }

        for(int i=0;i<75;i++){
            float a=Rand()*2*Mathf.PI,q=Mathf.Lerp(.29f,1.05f,Mathf.Sqrt(Rand()));
            var p=patch+new Vector3(Mathf.Cos(a)*1.40f*q,.013f+(1-Mathf.Clamp01(q))*.13f,Mathf.Sin(a)*.59f*q);
            float h=.09f+Rand()*.33f,ang=Rand()*6.2832f;
            var w=new Vector3(Mathf.Cos(ang),0,Mathf.Sin(ang))*(.009f+Rand()*.014f);
            var lean=new Vector3((Rand()-.5f)*.18f,0,(Rand()-.5f)*.14f);
            var m=p+Vector3.up*(h*.57f)+lean*.46f;
            var tip=p+Vector3.up*h+lean;
            var g=i%5==0?straw:grass;
            g.Triangle(p-w,p+w,m); g.Triangle(m,p+w,p-w);
            g.Triangle(m-w*.52f,m+w*.52f,tip); g.Triangle(tip,m+w*.52f,m-w*.52f);
        }
    }

    public void Reeds(StreetCinematic.Batch mats,StreetCinematic.Batch a,StreetCinematic.Batch b) {
        var spots=new[] {
            new Vector3(-35.3f,.21f,5.83f),new Vector3(-21.8f,.21f,-6.14f),
            new Vector3(-17.5f,.21f,6.15f),new Vector3(-7.1f,.21f,-6.22f),
            new Vector3(2.45f,.21f,6.10f),new Vector3(15.45f,.21f,6.03f),
            new Vector3(22.1f,.21f,-6.19f),new Vector3(34.3f,.21f,6.13f),
            new Vector3(7.94f,.21f,13.58f)
        };
        for(int i=0;i<spots.Length;i++) {
            var c=spots[i];
            // Broken puddle margins: flattened dark patches with tall narrow reeds in small bunches.
            mats.Annulus(c-Vector3.up*.004f,0,.35f+Rand()*.19f,0);
            for(int n=0;n<24;n++) {
                var g=n%4==0?b:a;
                var p=c+new Vector3((Rand()-.5f)*1.23f,0,(Rand()-.5f)*.48f);
                float h=.13f+Rand()*.48f;
                float r=.012f+Rand()*.026f;
                float angle=Rand()*6.2832f;
                var right=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*r;
                var mid=p+new Vector3((Rand()-.5f)*.13f,h*.57f,(Rand()-.5f)*.13f);
                var tip=mid+new Vector3((Rand()-.5f)*.18f,h*.43f,(Rand()-.5f)*.18f);
                g.Triangle(p-right,p+right,mid+right*.68f);
                g.Triangle(p-right,mid+right*.68f,mid-right*.68f);
                g.Triangle(mid-right*.68f,mid+right*.68f,tip);
                g.Triangle(p+right,p-right,mid+right*.68f);
                g.Triangle(mid+right*.68f,p-right,mid-right*.68f);
                g.Triangle(mid+right*.68f,mid-right*.68f,tip);
            }
        }
    }
    float Rand()=>(float)rng.NextDouble();

    Transform Load(string key) {
        var original=Resources.Load<GameObject>(Root+key);
        if(!original) return null;
        // The FBX root stores axis conversion; rotate a wrapper, never overwrite it.
        var model=new GameObject(key).transform;
        model.SetParent(parent,false);
        UnityEngine.Object.Instantiate(original,model,false);
        foreach(var rend in model.GetComponentsInChildren<MeshRenderer>()) {
            var slots=rend.sharedMaterials;
            for(int i=0;i<slots.Length;i++)
                slots[i]=MaterialFor(slots[i]?slots[i].name:"",key=="DeadTree");
            rend.sharedMaterials=slots;
            rend.shadowCastingMode=ShadowCastingMode.Off;
        }
        return model;
    }

    // Reserve the original northbound alley and the hatch approach for walking.
    void ClearServiceLane(Transform model) {
        var b=LocalBounds(model);
        if(b.min.y>2.35f || b.max.z<=7f || b.min.z>=25f || b.min.x>=11.94f || b.max.x<=8.06f)return;
        float west=8.04f-b.max.x, east=11.96f-b.min.x;
        float dx=Mathf.Abs(west)<Mathf.Abs(east)?west:east;
        model.localPosition+=Vector3.right*dx;
    }

    Bounds LocalBounds(Transform model) {
        var initialized=false; var result=new Bounds();
        foreach(var r in model.GetComponentsInChildren<MeshRenderer>()) {
            var a=r.localBounds;
            for(int mask=0; mask<8; mask++) {
                var p=new Vector3(
                    (mask&1)==0?a.min.x:a.max.x,(mask&2)==0?a.min.y:a.max.y,(mask&4)==0?a.min.z:a.max.z);
                var point=parent.InverseTransformPoint(r.transform.TransformPoint(p));
                if(initialized) result.Encapsulate(point); else { result=new Bounds(point,Vector3.zero); initialized=true; }
            }
        }
        return result;
    }

    Material MaterialFor(string source,bool bark) {

        string key="Industrial_Facade_Flr_1";
        if(bark) key="Tree_DeadBark";
        else if(source.StartsWith("Industrial_Roof",StringComparison.Ordinal)) key="Industrial_Roof_1";
        else if(source.StartsWith("Industrial_Walls_FLR_2",StringComparison.Ordinal)) key="Industrial_Walls_FLR_2";
        else if(source.StartsWith("Industrial_Walls_FLR_4",StringComparison.Ordinal)) key="Industrial_Walls_FLR_4";
        else if(source.StartsWith("Industrial_Walls",StringComparison.Ordinal)) key="Industrial_Walls_FLR_1";
        else if(source.StartsWith("Industrial_Trim",StringComparison.Ordinal)) key="Industrial_Trim_FLR_1";
        else if(source.StartsWith("Industrial_Windows",StringComparison.Ordinal)) key="Industrial_Windows_FLR_1";
        else if(source.StartsWith("Industrial_Masked",StringComparison.Ordinal)) key="Industrial_Maskedstuff_1";
        else if(source.StartsWith("Industrial_Bridge",StringComparison.Ordinal)) key="Industrial_Bridgemetal_1";

        if(materials.TryGetValue(key,out var m)) return m;
        var color=bark?new Color(.49f,.50f,.43f):new Color(.54f,.57f,.52f);
        m=owner.Keep(new Material(shader) {name=key+" / clima humedo"});
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Metallic",.02f);
        m.SetFloat("_Smoothness",bark?.29f:.41f);
        var tex=Resources.Load<Texture2D>(Root+key);
        if(tex) m.SetTexture("_BaseMap",tex);
        materials[key]=m;
        return m;
    }
}
}
