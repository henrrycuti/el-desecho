using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace ElDesecho {
    // BAMEN (CC BY 4.0); see Resources/ViewModels/BamenArms/BAMEN-CREDITS.txt.
    public sealed class BamenEquipmentGrip : MonoBehaviour {
        const string Path = "ViewModels/BamenArms/";
        const uint ViewLayer = 1u << 7;
        readonly List<Material> materials = new();
        Mesh filteredMesh;
        readonly Dictionary<string, Transform> bones = new();
        GameObject model;

        public static bool Mount(Transform tool, bool torch, string modelName) {
            if (!tool) return false;
            var source = Resources.Load<GameObject>(Path + "BamenArmsRig");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var arm = Resources.Load<Texture2D>(Path + "ArmBase");
            var hand = Resources.Load<Texture2D>(Path + "HandBase");
            if (!source || !shader || !arm || !hand) return false;
            var holder = new GameObject(modelName);
            holder.transform.SetParent(tool, false);
            var grip = holder.AddComponent<BamenEquipmentGrip>();
            if (grip.Setup(source, shader, arm, hand, torch)) return true;
            holder.SetActive(false);
            Release(holder);
            return false;
        }

        bool Setup(GameObject source, Shader shader, Texture2D arm, Texture2D hand, bool torch) {
            model = Instantiate(source, transform, false);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!skin || !skin.sharedMesh || skin.sharedMaterials.Length != 2) return false;
            foreach (var joint in model.GetComponentsInChildren<Transform>(true)) bones[joint.name] = joint;
            if (!HasArm(".R") || !HasArm(".L")) return false;
            var previous = skin.sharedMaterials;
            var mapped = new Material[2];
            for (int i=0; i<mapped.Length; i++) {
                bool glove = previous[i] && previous[i].name.Contains("Hand");
                var mat = new Material(shader) {name=glove ? "BAMEN / guante" : "BAMEN / manga"};
                var map = glove ? hand : arm;
                mat.SetTexture("_BaseMap", map);
                mat.SetFloat("_Smoothness", glove ? .31f : .17f);
                mat.SetTexture("_EmissionMap", map);
                mat.SetColor("_EmissionColor", new Color(.23f,.23f,.22f));
                mat.EnableKeyword("_EMISSION");
                var normal = Resources.Load<Texture2D>(Path+(glove?"HandNormal":"ArmNormal"));
                if (normal && normal.graphicsFormat.ToString().Contains("UNorm")) {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", .55f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                materials.Add(mat); mapped[i]=mat;
            }
            skin.sharedMaterials = mapped;
            skin.renderingLayerMask=ViewLayer;
            skin.shadowCastingMode=ShadowCastingMode.Off;
            skin.receiveShadows=false;
            skin.lightProbeUsage=LightProbeUsage.Off;
            skin.updateWhenOffscreen=true;
            model.transform.localScale=Vector3.one*(torch?.68f:.64f);
            foreach(var a in model.GetComponentsInChildren<Animator>(true)) a.enabled=false;
            if (torch) {
                if (!FilterRight(skin)) return false;
                var axis=new Vector3(-.255f,.19f,.948f).normalized;
                var handle=new Vector3(.085f,-.080f,.245f)+axis*.004f;
                Pose(".R",handle,axis,new Vector3(.64f,.77f,.08f),Vector3.zero,preserveArm:true);
            } else {
                Pose(".R",new Vector3(.065f,-.006f,-.017f),Vector3.up,new Vector3(-1f,.08f,.15f),new Vector3(.24f,-.25f,-.19f));
                Pose(".L",new Vector3(-.025f,-.035f,.021f),new Vector3(-1f,0,.27f),Vector3.up,new Vector3(-.25f,-.25f,-.19f));
            }
            return true;
        }

        bool HasArm(string side) => bones.ContainsKey("Arm_1"+side) && bones.ContainsKey("Arm_2"+side)
            && bones.ContainsKey("Hand_1"+side) && bones.ContainsKey("Finger_2_1"+side)
            && bones.ContainsKey("Finger_3_1"+side) && bones.ContainsKey("Finger_5_1"+side)
            && bones.ContainsKey("Finger_3_3"+side+"_end");

        bool FilterRight(SkinnedMeshRenderer skin) {
            var src=skin.sharedMesh;
            if (!src.isReadable) return false;
            var weights=src.boneWeights;
            if (weights.Length!=src.vertexCount) return false;
            var joints=skin.bones;
            var right=new bool[joints.Length];
            for(int i=0;i<right.Length;i++) right[i]=joints[i] && joints[i].name.EndsWith(".R",System.StringComparison.Ordinal);
            var keep=new bool[weights.Length];
            for (int i=0;i<weights.Length;i++) {
                var w=weights[i];
                float total=(right[w.boneIndex0]?w.weight0:0)+(right[w.boneIndex1]?w.weight1:0)
                    +(right[w.boneIndex2]?w.weight2:0)+(right[w.boneIndex3]?w.weight3:0);
                keep[i]=total>.5f;
            }
            filteredMesh=Instantiate(src);
            filteredMesh.name="BAMEN / brazo derecho";
            int count=0;
            for (int part=0;part<src.subMeshCount;part++) {
                var tris=src.GetTriangles(part);
                var list=new List<int>(tris.Length/2);
                for(int i=0;i<tris.Length;i+=3)
                    if(keep[tris[i]] && keep[tris[i+1]] && keep[tris[i+2]]) {
                        list.Add(tris[i]); list.Add(tris[i+1]); list.Add(tris[i+2]);
                    }
                count+=list.Count;
                filteredMesh.SetTriangles(list,part,false);
            }
            if(count<300) return false;
            skin.sharedMesh=filteredMesh;
            return true;
        }

        void Pose(string side, Vector3 center, Vector3 axis, Vector3 inward, Vector3 shoulder, bool preserveArm=false) {
            var upper=bones["Arm_1"+side]; var fore=bones["Arm_2"+side]; var wrist=bones["Hand_1"+side];
            var index=bones["Finger_2_1"+side]; var little=bones["Finger_5_1"+side];
            var middle=bones["Finger_3_1"+side]; var tip=bones["Finger_3_3"+side+"_end"];
            var sourceAxis=(index.position-little.position).normalized;
            var sourceIn=Vector3.ProjectOnPlane(tip.position-middle.position,sourceAxis).normalized;
            var sourceCenter=Vector3.Lerp(middle.position,tip.position,.50f)
                + (wrist.position-middle.position)*.16f;
            var targetIn=Vector3.ProjectOnPlane(inward,axis).normalized;
            var turn=transform.rotation*Quaternion.LookRotation(axis,targetIn)
                *Quaternion.Inverse(Quaternion.LookRotation(sourceAxis,sourceIn));
            if (preserveArm) {
                // Keep the authored wrist position and roll relative to the forearm.
                var anchor=transform.TransformPoint(center);
                var offset=upper.position-sourceCenter;
                upper.SetPositionAndRotation(anchor+turn*offset,turn*upper.rotation);
                return;
            }
            var wristRot=turn*wrist.rotation;
            var target=transform.TransformPoint(center)+turn*(wrist.position-sourceCenter);
            upper.position=transform.TransformPoint(shoulder);
            var direction=target-upper.position;
            float lenA=Vector3.Distance(upper.position,fore.position);
            float lenB=Vector3.Distance(fore.position,wrist.position);
            float dist=Mathf.Max(.01f,direction.magnitude);
            direction/=dist;
            float calcDist=Mathf.Clamp(dist,Mathf.Abs(lenA-lenB)+.001f,lenA+lenB-.001f);
            float along=(lenA*lenA-lenB*lenB+calcDist*calcDist)/(2f*calcDist);
            float rise=Mathf.Sqrt(Mathf.Max(0,lenA*lenA-along*along));
            var pole=transform.TransformDirection(new Vector3(side==".R"?.61f:-.61f,-1f,.06f));
            pole=Vector3.ProjectOnPlane(pole,direction).normalized;
            var elbow=upper.position+direction*along+pole*rise;
            upper.rotation=Quaternion.FromToRotation(fore.position-upper.position,elbow-upper.position)*upper.rotation;
            fore.rotation=Quaternion.FromToRotation(wrist.position-fore.position,target-fore.position)*fore.rotation;
            wrist.position=target;
            wrist.rotation=wristRot;
        }

        static void Release(Object asset) {
            if(!asset) return;
            if(Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);
        }
        void OnDestroy() {
            foreach(var mat in materials) Release(mat);
            Release(filteredMesh);
        }
    }
}