using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
static class StreetNight {
    internal static readonly Vector3 MoonDirection=new Vector3(.91f,.444f,.113f).normalized;

    internal static void Apply(Scene scene,StreetCinematic owner,Light fill) {
        var skyShader=Resources.Load<Shader>("Street/NightSky");
        if(skyShader) {
            foreach(var root in scene.GetRootGameObjects()) {
                var player=root.GetComponentInChildren<FirstPersonController>(true);
                if(!player || !player.head || !player.head.TryGetComponent<Camera>(out var cam)) continue;
                var sky=cam.GetComponent<Skybox>();
                if(!sky) sky=cam.gameObject.AddComponent<Skybox>();
                sky.material=owner.Keep(new Material(skyShader) {name="Cielo nocturno del prologo"});
                sky.material.SetVector("_MoonDirection",MoonDirection);
                cam.clearFlags=CameraClearFlags.Skybox;
                break;
            }
        }

        fill.name="Luz fria de luna";
        fill.transform.rotation=Quaternion.LookRotation(-MoonDirection,Vector3.up);
        fill.color=new Color(.67f,.76f,.80f);
        fill.intensity=.54f;

        // Small cold reflection from the alley fixture, not a beam acting as a waypoint.
        var pool=new GameObject("Visibilidad de la tapa").transform;
        pool.SetParent(owner.transform,false);
        pool.localPosition=new Vector3(9.20f,2.25f,20.10f);
        pool.localRotation=Quaternion.LookRotation(new Vector3(10f,.16f,21f)-pool.localPosition);
        var hatchLight=pool.gameObject.AddComponent<Light>();
        hatchLight.type=LightType.Spot; hatchLight.spotAngle=49f; hatchLight.innerSpotAngle=30f;
        hatchLight.range=5f; hatchLight.intensity=4f; hatchLight.color=new Color(.69f,.86f,.80f);
        hatchLight.shadows=LightShadows.None;

        var fogShader=Resources.Load<Shader>("Street/LowMist");
        if(!fogShader) return;
        var m=owner.Keep(new Material(fogShader) { name="Neblina a la altura de la vista" });
        var tex=owner.Keep(CreateMistTexture());
        m.SetTexture("_BaseMap",tex);
        m.SetVector("_FogTone",new Vector4(.205f,.279f,.268f,.19f));
        var mist=new StreetCinematic.Batch();
        for(int i=0;i<8;i++) {
            float x=-37f+i*10.9f;
            var across=new Vector3(i%2==0 ? .62f : -.75f,0,5.4f);
            float layer=i%3==0 ? 1.82f : i%3==1 ? 2.01f : 1.91f;
            mist.Decal(new Vector3(x,layer,-.38f),across,Vector3.up*.70f,i%2==0);
        }
        // Eye-height vapour hugs the alley flanks rather than forming a screen across the hatch.
        mist.Decal(new Vector3(8.74f,1.95f,13.8f),new Vector3(.70f,0,.33f),Vector3.up*.65f,false);
        mist.Decal(new Vector3(11.44f,1.86f,17.2f),new Vector3(.52f,0,-.32f),Vector3.up*.68f,true);
        var meshObject=new GameObject("Neblina a la altura de los ojos");
        meshObject.transform.SetParent(owner.transform,false);
        meshObject.AddComponent<MeshFilter>().sharedMesh=owner.Keep(mist.Make());
        var draw=meshObject.AddComponent<MeshRenderer>();
        draw.sharedMaterial=m; draw.shadowCastingMode=ShadowCastingMode.Off; draw.receiveShadows=false;
        draw.lightProbeUsage=LightProbeUsage.Off; draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }
    internal static Texture2D CreateMistTexture() {
        const int width=64, height=32;
        var tex=new Texture2D(width,height,TextureFormat.RGBA32,false,true) {
            name="Variacion de la neblina", wrapModeU=TextureWrapMode.Repeat, wrapModeV=TextureWrapMode.Clamp,
            filterMode=FilterMode.Bilinear};
        var pixels=new Color32[width*height];
        for(int y=0;y<height;y++) for(int x=0;x<width;x++) {
            float angle=2*Mathf.PI*x/width;
            float v=(y+.5f)/height;
            float a=Mathf.PerlinNoise(2+Mathf.Cos(angle)*1.025f,4+Mathf.Sin(angle)*1.025f+v*1.2f);
            float b=Mathf.PerlinNoise(8+Mathf.Sin(angle)*2.2f,5+Mathf.Cos(angle)*2.2f+v*2.1f);
            byte d=(byte)(255*Mathf.Clamp01((a*.75f+b*.25f-.20f)*1.42f));
            pixels[x+y*width]=new Color32(d,d,d,255);
        }
        tex.SetPixels32(pixels); tex.Apply(false,true);
        return tex;
    }
}
}
