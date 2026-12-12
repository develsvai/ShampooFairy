using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static ShampooFairy.Mvp.MvpManor;
using Object = UnityEngine.Object;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpBuilder
    {
        public const string Path="Assets/Scenes/PortalHouse.unity";
        const string SettingsPath="Assets/MVP/Playtest.asset";
        static readonly Dictionary<string,Material> Materials=new Dictionary<string,Material>();
        static Transform root, architecture, decor, grounds, interior;
        static readonly string[] Accent={"58BFAF","F58B79","80A8E7","E6A547","BC8FE5"};

        [MenuItem("Tools/Shampoo Fairy/Portal House/Open scene")]
        static void Open()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Path);
        }

        public static void BuildBatch()
        {
            if(!Application.isBatchMode) throw new InvalidOperationException("Generate in a batch editor only.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Materials.Clear();
            if(!AssetDatabase.IsValidFolder("Assets/MVP/Materials")) AssetDatabase.CreateFolder("Assets/MVP","Materials");
            root=Group("Bubble Manor  /  30 rooms");
            architecture=Group("Walls and 38 doors",root);
            interior=Group("First person interior",root);
            decor=Group("Furniture",root);
            grounds=Group("Garden",root);
            ManorFloor.Create(Group("Parquet",root),Mat("FFFFFF","Floor"));
            BuildWalls();
            var ceiling=Shape("Ceiling",interior,Vector3.up*4.7f,new Vector3(90,.2f,60),"FFF1D9");
            ceiling.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            var fairySpawn = Point(55.5f,11.5f);
            var virusSpawn = Point(15.5f,9.5f);
            Furnish(fairySpawn, virusSpawn);
            InteriorDetails(interior);
            interior.gameObject.SetActive(false);
            Garden();
            var game=Group("Portal House").gameObject;
            var match=game.AddComponent<MvpMatch>();
            game.AddComponent<MvpHud>();
            match.Settings=AssetDatabase.LoadAssetAtPath<MvpSettings>(SettingsPath);
            if(!match.Settings)
            {
                GameObject Model(string name) =>
                    AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/FairyModels/Prefabs/{name}.prefab");
                match.Settings=ScriptableObject.CreateInstance<MvpSettings>();
                match.Settings.phantom=Model("Phantom");
                match.Settings.fuzzy=Model("Fuzzy");
                match.Settings.shampoo=Model("Shampoo");
                match.Settings.poisonVial=Model("PoisonVial");
                match.Settings.portalActive=Model("PortalActive");
                match.Settings.portalInactive=Model("PortalInactive");
                if(!match.Settings.HasModels) throw new Exception("Missing FairyModels prefab");
                AssetDatabase.CreateAsset(match.Settings,SettingsPath);
            }
            match.ViewCamera=Lights();
            match.Interior=interior.gameObject;
            match.FairySpawn=fairySpawn;
            match.VirusSpawn=virusSpawn;
            match.Overview=false;
            match.AutoStart=true;
            var grid=new MvpGrid();
            CheckDoorways(grid, match.ViewCamera);
            var reserved=new HashSet<int>();
            Vector3 Safe(int col,int row)
            {
                var at=Point(col+.5f,row+.5f);
                int room=RoomIndex(col,row);
                if(room<0)throw new Exception("Point outside mansion "+at);
                int cell=Enumerable.Range(0,grid.Walkable.Length).Where(i=>grid.CanStand(i)&&!reserved.Contains(i)
                    && RoomIndex(i%MvpGrid.Width,MvpGrid.Depth-1-i/MvpGrid.Width)==room)
                    .OrderBy(i=>(MvpGrid.Center(i)-at).sqrMagnitude).First();
                reserved.Add(cell);
                return MvpGrid.Center(cell);
            }
            match.FairySupplies=new[]{Safe(49,14),Safe(42,29),Safe(22,23),Safe(7,12),Safe(25,10),Safe(37,31)};
            match.VirusSupplies=new[]{Safe(12,7),Safe(2,22),Safe(31,18),Safe(47,7),Safe(56,27),Safe(28,26)};
            match.PortalPoints=new[]{
                Safe(49,11),Safe(11,15),Safe(17,11),Safe(6,17),Safe(16,16),
                Safe(11,22),Safe(7,27),Safe(16,24),Safe(10,31),Safe(16,31),
                Safe(22,7),Safe(27,6),Safe(32,6),Safe(37,5),Safe(21,10),
                Safe(30,11),Safe(38,10),Safe(22,17),Safe(25,15),Safe(29,15),
                Safe(37,17),Safe(42,6),Safe(49,5),Safe(54,5),Safe(56,7),
                Safe(42,11),Safe(49,18),Safe(45,17),Safe(53,17),Safe(57,18),
                Safe(22,28),Safe(30,23),Safe(27,29),Safe(36,25),Safe(37,32),
                Safe(44,23),Safe(42,26),Safe(48,24),Safe(44,30),Safe(49,36),
                Safe(55,24),Safe(53,28),Safe(44,36),Safe(53,33),Safe(56,38),
                Safe(7,3),Safe(17,3),Safe(2,12),Safe(2,31),Safe(16,35)
            };
            if(!EditorSceneManager.SaveScene(scene,Path)) throw new Exception("Save failed");
            AssetDatabase.SaveAssets();
            Debug.Log($"MANOR_BUILT cells={grid.WalkableCount} portals={match.PortalPoints.Length} materials={Materials.Count}");
            MvpValidation.Capture(match.ViewCamera,"Manor");
        }

        static void CheckDoorways(MvpGrid grid, Camera camera)
        {
            int Room(int cell) => RoomIndex(cell % MvpGrid.Width, MvpGrid.Depth - 1 - cell / MvpGrid.Width);
            var connected = new HashSet<(int,int)>();
            for (int i = 0; i < grid.Walkable.Length; i++)
                if (grid.CanStand(i))
                    foreach (var next in grid.Neighbors(i))
                        if (Room(i) != Room(next)) connected.Add((Room(i), Room(next)));
            var missing = Gates.Where(g => !connected.Contains((g.left,g.right)))
                .Select(g => $"{Names[g.left]} ↔ {Names[g.right]}").ToArray();
            if (missing.Length == 0) return;
            MvpValidation.Capture(camera, "Manor-blocked");
            throw new InvalidOperationException("Blocked doorways: " + string.Join(", ",missing));
        }

        static Camera Lights()
        {
            RenderSettings.skybox=null;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.66f,.71f,.83f);
            var sun=Group("Afternoon sunlight").gameObject.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(54,-34,0);
            sun.intensity=1.08f;
            sun.color=new Color(1,.93f,.83f);
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.76f;
            sun.shadowBias=.015f;
            sun.shadowNormalBias=.2f;
            RenderSettings.sun=sun;
            var cam=Group("Main Camera").gameObject.AddComponent<Camera>();
            cam.tag="MainCamera";
            cam.orthographic=true;
            cam.orthographicSize=30;
            cam.backgroundColor=Tint("193947");
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.transform.position=new Vector3(0,36,-29);
            cam.transform.rotation=Quaternion.LookRotation(-cam.transform.position);
            cam.nearClipPlane=.1f;
            cam.farClipPlane=120;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            return cam;
        }

        static Transform Group(string name,Transform parent=null)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        internal static Color Tint(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var c);
            return c;
        }

        static Material Mat(string hex,string id=null)
        {
            string key=id??hex;
            if(Materials.TryGetValue(key,out var m)) return m;
            string path=$"Assets/MVP/Materials/{key}.mat";
            m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m)
            {
                m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m,path);
            }
            m.SetColor("_BaseColor",Tint(hex));
            m.SetFloat("_Smoothness",.1f);
            EditorUtility.SetDirty(m);
            Materials[key]=m;
            return m;
        }

        static Transform Shape(string name,Transform parent,Vector3 pos,Vector3 size,string color,
            bool solid=false,PrimitiveType type=PrimitiveType.Cube)
        {
            var go=GameObject.CreatePrimitive(type);
            go.name=name;
            go.transform.SetParent(parent,false);
            go.transform.position=pos;
            go.transform.localScale=size;
            if(solid) go.layer=8;
            else Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial=Mat(color);
            return go.transform;
        }

        // Door numbers refer to the rooms they join. All other shared edges are solid.
        static readonly (int left,int right,int center)[] Gates={
            (0,9,11),(0,1,7),(0,2,16),(0,3,11),(1,28,17),(3,4,25),(3,5,11),(4,6,17),
            (5,6,31),(4,18,25),(6,18,30),(5,29,6),(7,9,24),(8,9,35),(9,10,24),
            (9,11,35),(10,11,17),(10,18,22),(9,14,11),(12,14,48),(12,13,5),(14,15,17),
            (14,16,17),(14,17,11),(14,23,49),(18,19,28),(19,20,23),(20,21,36),(21,23,30),
            (22,23,45),(24,23,27),(24,26,55),(23,25,45),(23,26,33),(27,28,4),(28,29,2),
            (27,0,11),(11,19,29)
        };

        static void BuildWalls()
        {
            var opened=new HashSet<(int,int)>();
            foreach(bool vertical in new[]{false,true})
            for (int k=0;k<=(vertical?60:40);k++)
            {
                int n=vertical?40:60;
                int start=0, previous=0;
                for(int i=0;i<=n;i++)
                {
                    int a=vertical?RoomIndex(k-1,i):RoomIndex(i,k-1);
                    int b=vertical?RoomIndex(k,i):RoomIndex(i,k);
                    int kind=a==b || i==n ? 0 : Mathf.Min(a,b)==-1 ? 2 : 1;
                    if(kind==1)
                    foreach(var g in Gates)
                    {
                        if(!((a==g.left && b==g.right)||(b==g.left && a==g.right))) continue;
                        // South-east doors meet around a bend. One opening per pair.
                        if(vertical && g.left==0 && g.right==2)continue;
                        if(!vertical && ((g.left==24 && g.right==23)||(g.left==23 && g.right==26)))continue;
                        if(i<g.center-1 || i>=g.center+1) continue;
                        kind=3;
                        opened.Add((g.left,g.right));
                    }
                    if(kind==previous)continue;
                    var at=vertical?Point(k,(i+start)*.5f):Point((i+start)*.5f,k);
                    float len=(i-start)*1.5f;
                    Vector3 Size(float w,float h,float depth)=>vertical?new Vector3(depth,h,w):new Vector3(w,h,depth);
                    if(previous==3)
                    {
                        Shape("Brass sill",architecture,at+Vector3.up*.018f,Size(len,.034f,.48f),"FFD687");
                        Shape("Lintel",interior,at+Vector3.up*3.92f,Size(len,1.36f,.36f),"FFE2B5");
                        Shape("Door casing",interior,at+Vector3.up*3.24f,Size(len+.48f,.23f,.5f),"9B5C40");
                        foreach(int side in new[]{-1,1})
                        {
                            var post=at+(vertical?Vector3.forward:Vector3.right)*(len*.5f*side);
                            Shape("Door frame",architecture,post+Vector3.up*.74f,Size(.39f,1.48f,.51f),"955736");
                            Shape("Post cap",architecture,post+Vector3.up*1.53f,Size(.43f,.12f,.55f),"FFD687");
                            Shape("Jamb",interior,post+Vector3.up*2.39f,Size(.39f,1.66f,.51f),"955736");
                            Shape("Corner",interior,post+Vector3.up*3.24f,Size(.49f,.31f,.54f),"FFD687");
                        }
                    }
                    else if(previous>0)
                    {
                        float h=previous==2?1.48f:1.12f;
                        var upper=Shape("Wallpaper",interior,at+Vector3.up*((4.6f+h)*.5f),Size(len+.355f,4.6f-h,.36f),
                            previous==2?"9ACCCC":"FFE2B5");
                        upper.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                        Shape("Cornice",interior,at+Vector3.up*4.46f,Size(len+.43f,.28f,.51f),"FFF3DA");
                        Shape("Wall",architecture,at+Vector3.up*h*.5f,Size(len+.31f,h,.32f),"926354",true);
                        Shape("Plaster",architecture,at+Vector3.up*(h*.57f),Size(len+.27f,h*.72f,.35f),
                            previous==2?"82AAC0":"FFE1B1");
                        Shape("Crown",architecture,at+Vector3.up*(h+.045f),Size(len+.43f,.12f,.44f),"674657");
                        Shape("Oak trim",architecture,at+Vector3.up*(h+.135f),Size(len+.4f,.065f,.32f),"D18F61");
                    }
                    start=i;previous=kind;
                }
            }
            if(opened.Count!=Gates.Length || architecture.Cast<Transform>().Count(t=>t.name=="Brass sill")!=Gates.Length)
                throw new Exception("Each gate must have exactly one physical opening.");
        }
    }
}
