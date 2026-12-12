using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static ShampooFairy.Mvp.MvpManor;
using Object = UnityEngine.Object;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpBuilder
    {
        static Bounds Measure(GameObject item)
        {
            var rr=item.GetComponentsInChildren<Renderer>();
            var bounds=rr.First().bounds;
            foreach(var r in rr)bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static Material Repaint(Material source,string accent)
        {
            var key=source ? source.name.ToLowerInvariant() : "white";
            string color=key.Contains("dark")?"55455C":
                key.Contains("white")?"FFF9EA":
                key.Contains("plant")||key.Contains("green")?"4CBA83":
                key.Contains("wood")?"BB724D":key.Contains("metal")?"95BACA":
                key.Contains("glass")?"8BE9EB":key.Contains("black")?"313044":
                key.Contains("fabric")||key.Contains("carpet")?"":key.Contains("light")?"FFF3C9":"";
            return Mat(color.Length==0?accent:color);
        }

        static void Surface(GameObject item,string accent)
        {
            foreach(var r in item.GetComponentsInChildren<Renderer>())
                r.sharedMaterials=r.sharedMaterials.Select(m=>Repaint(m,accent)).ToArray();
            foreach(var c in item.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        static void Block(Transform parent,Bounds b)
        {
            var t=Group("Footprint",parent);
            t.position=new Vector3(b.center.x,0,b.center.z);
            t.gameObject.layer=8;
            var box=t.gameObject.AddComponent<BoxCollider>();
            box.center=Vector3.up*.8f;
            box.size=new Vector3(b.size.x,1.6f,b.size.z);
        }

        static Bounds Item(string name,float col,float row,float width,int yaw=0,string color=null,float lift=0)
        {
            var file=$"Assets/ThirdParty/KenneyFurniture/Models/{name}.fbx";
            var g=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file));
            g.name=name;
            g.transform.SetParent(decor,false);
            g.transform.localScale*=width/Measure(g).size.x;
            g.transform.rotation=Quaternion.Euler(0,yaw,0);
            var b=Measure(g);
            g.transform.position+=Point(col,row)+Vector3.up*lift-new Vector3(b.center.x,b.min.y,b.center.z);
            Surface(g,color??Accent[(int)(row+col)%5]);
            b=Measure(g);
            if(lift==0 && !name.StartsWith("rug")) Block(decor,b);
            return b;
        }

        const string FurniturePath = "Assets/FairyFurniture/Prefabs/";

        // Keep the author's mesh, palette and single box collider on a connected prefab.
        // The local origin is on the floor and the front faces -Z (toward increasing rows).
        static Bounds Place(string name, float col, float row, int yaw = 0, float scale = 2.1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FurniturePath + name + ".prefab");
            if (!prefab) throw new InvalidOperationException("Missing FairyFurniture prefab " + name);
            var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, decor);
            var t = item.transform;
            t.localScale = Vector3.one * scale;
            t.SetPositionAndRotation(Point(col, row), Quaternion.Euler(0, yaw, 0));
            item.layer = 8;
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            return item.GetComponent<MeshRenderer>().bounds;
        }

        static void Furnish()
        {
            var container = decor;
            void Room(int index) => decor = Group(Names[index], container);
            void Plant(float x, float y) => Item("pottedPlant", x, y, 1.5f, 0, "46B783");
            void Books(float x, float y, int yaw = 180)
            {
                Place("Bookshelf", x, y, yaw);
                var stand = Place("Nightstand", x+1.5f, y, yaw);
                Item("books", x+1.5f, y, .9f, yaw, "F57870", stand.max.y);
            }
            void Bed(int id, float x, float y, string accent)
            {
                Room(id);
                Place("Bed", x, y, 0, 2.3f);
                var cabinet = Place("Nightstand", x+1.65f, y-1.05f);
                Item("lampRoundTable", x+1.65f, y-1.05f, .82f, 0, "FFCB69", cabinet.max.y);
                Item("rugRounded", x+.65f, y+2.25f, 3.4f, 0, accent);
            }
            void Work(int id, float x, float y)
            {
                Room(id);
                var desk = Place("Desk", x, y);
                Item("laptop", x, y, 1.12f, 0, "5382AC", desk.max.y);
                Place("Chair", x, y+1.1f, 180);
                Place("FloorLamp", x-1.65f, y);
            }
            void Kitchen(int id, float x, float y, bool alongWest = false)
            {
                Room(id);
                int yaw = alongWest ? -90 : 0;
                float X(float d) => alongWest ? x : x+d;
                float Y(float d) => alongWest ? y-d : y;
                Place("Fridge", x, y, yaw);
                Item("kitchenStove", X(1.13f), Y(1.13f), 1.72f, yaw);
                var counter = Place("KitchenCounter", X(2.95f), Y(2.95f), yaw);
                Item("kitchenCoffeeMachine", X(3.56f), Y(3.56f), .86f, yaw, "F16D6A", counter.max.y);
                Item("kitchenSink", X(4.79f), Y(4.79f), 1.75f, yaw);
            }
            void DiningSet(float x, float y)
            {
                Place("DiningTable", x, y);
                Place("Chair", x, y-1.55f);
                Place("Chair", x, y+1.55f, 180);
                Place("Chair", x-1.55f, y, -90);
                Place("Chair", x+1.55f, y, 90);
            }
            void ReadingNook(float x, float y)
            {
                Place("Sofa", x, y, 0, 2.28f);
                var table = Item("tableCoffee", x, y+1.75f, 2.45f);
                Item("books", x+.28f, y+1.75f, .86f, 0, "F57870", table.max.y);
                Place("FloorLamp", x+2.13f, y);
            }

            Room(0);
            ReadingNook(7.5f,7.15f);
            Place("Armchair",5.25f,9.55f,-90);
            Place("Armchair",9.75f,9.55f,90);
            Item("rugRound",7.5f,9.5f,5,0,"C4779D");
            Plant(19,7); Place("Sofa",14.6f,7.05f);
            Item("rugRound",15.6f,9.8f,5,0,"C4779D");
            Item("coatRackStanding",12.25f,13.75f,1.45f);
            Place("Bookshelf",19.25f,9.2f,90);

            Room(1);
            Place("Wardrobe",7.98f,17.4f,90);
            Place("Wardrobe",5.45f,19,180);
            Room(2); Plant(14,14); Plant(19,14); Plant(19,19); Plant(14,19);
            Place("Bench",16.5f,19.2f,180);
            Bed(3,6.4f,22.3f,"799BDB"); Plant(12,26.95f); Books(6,28);
            Room(4); ReadingNook(16,21.12f); Plant(14,26);
            Kitchen(5,4.93f,30);
            Work(6,15.6f,28.25f); Plant(19,33);

            Room(7);
            foreach (float x in new[] {21.3f,22.6f,23.9f}) Place("ArcadeCabinet",x,3.15f);
            var tv = Item("cabinetTelevision",27,3.3f,4.6f);
            Item("televisionModern",27,3.3f,3.4f,0,"465574",tv.max.y);
            Item("rugRectangle",26.9f,5.4f,4.3f,0,"EE9463");
            Place("Armchair",26.2f,6.55f,180); Place("Armchair",27.78f,6.55f,180);
            Room(8); ReadingNook(34,3.25f); Plant(31,3); Plant(39,3);
            Room(9); Place("Bench",28,9.8f); Plant(30,9.9f);
            Kitchen(10,20.96f,18.95f,true);
            Room(11);
            DiningSet(30.75f,16.55f); DiningSet(36.2f,16.55f);
            Plant(28,14); Plant(39,14); Place("Bookshelf",38.55f,19.3f,180);

            Bed(12,43.6f,5,"F28D6F"); Plant(50,8);
            Place("Wardrobe",48.7f,4.05f);
            Room(13); Books(53,2,0); Plant(58,2);
            foreach (float x in new[] {55.96f,57.2f}) Place("Crate",x,3.55f);
            Place("Crate",57.2f,4.75f);
            Room(14); Place("Bench",44.25f,9.8f); Plant(46.1f,9.9f);
            Plant(47.72f,14.35f); Place("FloorLamp",50.36f,15.1f);
            Bed(15,42.15f,15.3f,"4DC4A4"); Plant(46,19);
            Room(16); Place("Bed",55.75f,16.3f,90); Plant(58,19);

            Room(17);
            const float bathScale = 2.58f;
            Place("Bathtub",57.3f,11.45f,90,bathScale);
            // Keep the second rank of fairy spawns clear of the vanity doors.
            Place("BathroomVanity",52.52f,9.63f,0,1.95f);
            Place("BathroomVanity",53.78f,9.63f,0,1.95f);
            Item("rugRounded",54.5f,12.9f,4.5f,0,"41B7B8");
            Plant(58,14);
            Item("toilet",52,14,1.48f,180);
            var drops = Group("Bath bubbles",decor);
            for (int i=0; i<21; i++)
            {
                float diameter = .36f+.11f*(i%4);
                var surface = Point(57.3f+Mathf.Sin(i*17)*.34f,10.43f+i*.101f)+Vector3.up*(.575f*bathScale);
                Shape("Foam",drops,surface+Vector3.up*(diameter*.33f),
                    Vector3.one*diameter,i%3==0?"AEEDFF":"F8FFFF",false,PrimitiveType.Sphere);
            }
            Room(18); Plant(20.9f,21); Plant(23.2f,31);
            Place("Bench",23.25f,25,90);
            Bed(19,26.75f,22.7f,"AF8FDE"); Books(25.5f,31);
            Place("Armchair",31.5f,30,90); Place("Wardrobe",31.25f,21);
            Work(20,35.5f,21.3f); Place("Bookshelf",34.16f,27.32f,180);
            Place("Bookshelf",39.2f,24.5f,90);
            Work(21,35.6f,32.2f);
            Bed(22,42.5f,22,"AB80D9"); Plant(46,21);
            Room(23); Plant(41.2f,31.2f); Plant(50,24); Place("Bench",48.95f,39.2f,180);
            Item("rugRound",48.8f,29.9f,5.1f,0,"DC8960");
            Bed(24,53.2f,22.3f,"F4A74B"); Item("bear",57.2f,22,1.52f); Books(56,28.8f);
            Bed(25,42.5f,34,"7BAADA"); Plant(46,39);
            Room(26); Item("washer",53,38.9f,2,180); Item("dryer",54.4f,38.9f,2,180);
            Item("washerDryerStacked",57.6f,31.4f,2); Place("Crate",57.5f,36);
            Room(27); Plant(5,2); Plant(19,2); Place("Bench",11,2);
            Room(28); Place("Bench",1.75f,8,-90); Plant(1.8f,26);
            Room(29); Place("Bench",10,36,180); Plant(19,36);
            decor=container;
        }

        static void Garden()
        {
            Shape("Lawn",grounds,Vector3.down*.25f,new Vector3(172,.48f,130),"26505C");
            var rng=new System.Random(42);
            for(int i=0;i<260;i++)
            {
                float x=(float)rng.NextDouble()*84-12;
                float y=(float)rng.NextDouble()*58-9;
                int c=Mathf.FloorToInt(x),r=Mathf.FloorToInt(y);
                if(Enumerable.Range(-1,3).Any(dx=>Enumerable.Range(-1,3).Any(dy=>RoomIndex(c+dx,r+dy)>=0)))continue;
                var p=Point(x,y);
                float s=.9f+(float)rng.NextDouble()*2.4f;
                Shape("Topiary",grounds,p,new Vector3(s,s*1.1f,s),new[]{"317873","39877B","37716B","2F696C"}[i%4],false,PrimitiveType.Sphere);
                if(i%3==0) Shape("Flower",grounds,p+Vector3.up*(s*.54f),new Vector3(.38f,.22f,.38f),"FFAF89",false,PrimitiveType.Sphere);
            }
        }
    }
}
