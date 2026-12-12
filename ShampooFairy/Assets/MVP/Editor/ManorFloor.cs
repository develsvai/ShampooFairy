using System.IO;
using UnityEditor;
using UnityEngine;
using static ShampooFairy.Mvp.MvpManor;

namespace ShampooFairy.Mvp.Editor
{
    // One atlas, one draw for the floor. Pattern coordinates stay continuous across thresholds.
    internal static class ManorFloor
    {
        private const int Pixels = 32, Width = 60 * Pixels, Height = 40 * Pixels;
        private static readonly string[] Palette = {
            "E5AB78","D29F78","92C5A3","E4B481","DCAB8B","BDD9CB","E6BA82",
            "DF9A71","C79474","E6C297","A6D2C3","D9A271","DBAB89","BD8C6D",
            "E6C297","B6CBAF","E9AF91","A1DFDD","EDCA9F","DEAD84","D69F71",
            "CD9265","DEC2BC","E6C297","E9B899","E7B283","ADC9D3","83A4AF","83A4AF","83A4AF"
        };

        public static void Create(Transform parent, Material material)
        {
            const string path = "Assets/MVP/Materials/Parquet.png";
            var texture = new Texture2D(Width,Height,TextureFormat.RGB24,false);
            var colors = new Color32[Width * Height];
            var bases = System.Array.ConvertAll(Palette, MvpBuilder.Tint);
            var garden = MvpBuilder.Tint("26505C");
            for (int v=0; v<Height; v++)
            for (int u=0; u<Width; u++)
            {
                int col=u/Pixels, row=v/Pixels;
                int id=RoomIndex(col,row);
                Color color = garden;
                int x=u%Pixels, y=v%Pixels;
                if (id >= 0)
                {
                    color = bases[id];
                    bool tiles = id==2 || id==5 || id==10 || id==17 || id==26;
                    if (tiles)
                    {
                        if ((col+row)%2==0) color=Color.Lerp(color,Color.white,.17f);
                        if (x==0 || y==0) color*=.89f;
                        if (x==1 || y==1) color=Color.Lerp(color,Color.white,.47f);
                        if (Mathf.Min(x,31-x)+Mathf.Min(y,31-y)<4) color*=.78f;
                        if (id==17 && Mathf.Abs(x-16)+Mathf.Abs(y-16)<3) color*=.91f;
                    }
                    else
                    {
                        int plank=v/16, h=v%16, offset=u+(plank%3)*27;
                        int noise=(plank*43+offset/80*31+id*13)%11;
                        color*=.95f+noise*.009f;
                        if (h==0 || offset%80==0) color*=.91f;
                        if (h==1) color=Color.Lerp(color,Color.white,.08f);
                    }
                    int d=32;
                    if (RoomIndex(col-1,row)!=id) d=x;
                    if (RoomIndex(col+1,row)!=id) d=Mathf.Min(d,31-x);
                    if (RoomIndex(col,row-1)!=id) d=Mathf.Min(d,y);
                    if (RoomIndex(col,row+1)!=id) d=Mathf.Min(d,31-y);
                    if(d<14) color*=.70f+d*.021f;
                    if(d==11) color*=.90f;
                    if (id==9 || id==14 || id==18 || id==23)
                    {
                        if(d==13 || d==14) color=Color.Lerp(color,new Color(.94f,.56f,.34f),.65f);
                        if(d==15) color=Color.Lerp(color, Color.white,.45f);
                    }
                }
                else if((col*29+row*13)%7==1) color*=1.05f;
                color.a=1;
                colors[(Height-v-1)*Width+u]=color;
            }
            texture.SetPixels32(colors);
            texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            EditorUtility.SetDirty(material);
            // Built-in quad faces the local negative Z axis.
            var floor=GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name="Manor parquet and tile";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(parent,false);
            floor.transform.localRotation=Quaternion.Euler(90,0,0);
            floor.transform.localScale=new Vector3(90,60,1);
            floor.GetComponent<Renderer>().sharedMaterial=material;
            var support=parent.gameObject.AddComponent<BoxCollider>();
            support.center=new Vector3(0,-.5f,0);
            support.size=new Vector3(90,1,60);
        }
    }
}
