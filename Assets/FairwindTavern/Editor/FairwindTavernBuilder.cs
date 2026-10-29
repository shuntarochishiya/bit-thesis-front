#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Drop-in tavern scene generator for Unity 2022.3 Built-in. Menu: Tools > Fairwind Tavern > Build Scene.</summary>
public static class FairwindTavernBuilder
{
    const string SceneFolder = "Assets/FairwindTavern/Scenes";
    const string MatFolder = "Assets/FairwindTavern/Materials";
    static Transform root;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly Dictionary<string, string> sourcePrefabs = new Dictionary<string, string> {
        {"barrel", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Barrel_01.prefab"},
        {"barrel2", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Barrel_02.prefab"},
        {"lantern", "SyntyStudios/PolygonAdventure/Prefabs/Items/SM_Item_Lantern_01.prefab"},
        {"books", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Book_01.prefab"},
        {"cheese", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Cheese_01.prefab"},
        {"meat", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Meat_01.prefab"},
        {"basket", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Basket_01.prefab"},
        {"chest", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Chest_01.prefab"},
        {"pot", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Pot_01.prefab"},
        {"sack", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Sack_01.prefab"},
        {"crate", "SyntyStudios/PolygonKnights/Prefabs/Props/SM_Prop_Crate_01.prefab"},
        {"banner", "SyntyStudios/PolygonKnights/Prefabs/Props/SM_Prop_Banner_01.prefab"},
        {"brazier", "SyntyStudios/PolygonKnights/Prefabs/Props/SM_Prop_Brazier_01.prefab"},
        {"scroll", "SyntyStudios/PolygonAdventure/Prefabs/Props/SM_Prop_Scroll_01.prefab"}
    };

    [MenuItem("Tools/Fairwind Tavern/Build Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureFolder("Assets/FairwindTavern"); EnsureFolder(SceneFolder); EnsureFolder(MatFolder);
        mats.Clear();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        root = new GameObject("FAIRWIND TAVERN - EDITABLE").transform;
        Material wood = Mat("WalnutWood", new Color(.34f,.185f,.10f));
        Material woodLight = Mat("HoneyWood",new Color(.54f,.33f,.16f));
        Material trim = Mat("DarkBeams",new Color(.19f,.105f,.065f));
        Material plaster = Mat("WarmPlaster",new Color(.72f,.63f,.48f));
        Material stone = Mat("HearthStone",new Color(.31f,.30f,.31f));
        Material stone2 = Mat("FloorStone",new Color(.43f,.38f,.33f));
        Material warm = Mat("AmberGlass", new Color(1f,.56f,.17f), true);
        Material metal = Mat("Iron",new Color(.19f,.20f,.22f));
        Material carpet = Mat("RugBurgundy",new Color(.36f,.10f,.13f));
        Material red = Mat("FabricRed",new Color(.55f,.16f,.13f));
        Material moss = Mat("DeepGreen",new Color(.14f,.24f,.17f));

        Transform structure = Group("01 - Architecture");
        // 16m x 12m. Front faces the camera at negative Z; front wall kept low for an easy overview.
        Block("Foundation", new Vector3(0,-.20f,0),new Vector3(16.8f,.45f,12.8f),stone,structure);
        Block("Timber floor",new Vector3(0,.02f,0),new Vector3(15.8f,.16f,11.8f),woodLight,structure);
        for(int i=0;i<20;i++) Block("Floor plank "+i,new Vector3(-7.5f+i*.79f,.115f,0),new Vector3(.035f,.02f,11.65f),trim,structure);
        Block("Back plaster",new Vector3(0,2.35f,6f),new Vector3(16.2f,4.7f,.28f),plaster,structure);
        Block("Left plaster",new Vector3(-8f,2.35f,0),new Vector3(.28f,4.7f,12.1f),plaster,structure);
        Block("Right plaster",new Vector3(8f,2.35f,0),new Vector3(.28f,4.7f,12.1f),plaster,structure);
        // Half-height front wall gives a dollhouse presentation and keeps entrance visibly open.
        Block("Front half-wall LEFT",new Vector3(-5.15f,.62f,-6f),new Vector3(5.5f,1.24f,.28f),plaster,structure);
        Block("Front half-wall RIGHT",new Vector3(5.15f,.62f,-6f),new Vector3(5.5f,1.24f,.28f),plaster,structure);
        for(float x=-7.8f;x<=7.9f;x+=3.9f) {
            Block("Back wooden upright",new Vector3(x,2.38f,5.80f),new Vector3(.22f,4.75f,.30f),trim,structure);
            Block("Front wooden upright",new Vector3(x,.67f,-5.81f),new Vector3(.23f,1.32f,.3f),trim,structure);
        }
        foreach(float z in new[]{-5.78f, 0f, 5.78f}){
            Block("Left timber upright",new Vector3(-7.80f,2.40f,z),new Vector3(.34f,4.8f,.32f),trim,structure);
            Block("Right timber upright",new Vector3(7.80f,2.40f,z),new Vector3(.34f,4.8f,.32f),trim,structure);
        }
        Block("Back top beam",new Vector3(0,4.65f,5.8f),new Vector3(16f,.34f,.32f),trim,structure);
        Block("Left top beam",new Vector3(-7.8f,4.65f,0),new Vector3(.35f,.34f,12f),trim,structure);
        Block("Right top beam",new Vector3(7.8f,4.65f,0),new Vector3(.35f,.34f,12f),trim,structure);
        foreach(float x in new[]{-4.6f,0f,4.6f}) Block("Exposed ceiling beam",new Vector3(x,4.55f,0),new Vector3(.30f,.32f,11.8f),trim,structure);
        foreach(float x in new[]{-3.5f,3.5f}) {
            Block("Back window frame",new Vector3(x,3.25f,5.63f),new Vector3(1.7f,1.7f,.14f),trim,structure);
            Block("Amber window insert",new Vector3(x,3.25f,5.54f),new Vector3(1.38f,1.38f,.08f),warm,structure);
            Block("Window divider",new Vector3(x,3.25f,5.47f),new Vector3(.12f,1.6f,.12f),trim,structure);
        }
        Block("Entrance lintel",new Vector3(0,2.6f,-5.8f),new Vector3(2.7f,.4f,.4f),wood,structure);
        Block("Entrance left post",new Vector3(-1.38f,1.40f,-5.8f),new Vector3(.30f,2.8f,.40f),wood,structure);
        Block("Entrance right post",new Vector3(1.38f,1.40f,-5.8f),new Vector3(.30f,2.8f,.40f),wood,structure);

        Transform bar = Group("02 - Long Tavern Bar");
        Block("Long counter body",new Vector3(4.9f,.64f,2.8f),new Vector3(5.3f,1.28f,1.0f),wood,bar);
        Block("Thick polished counter top",new Vector3(4.9f,1.36f,2.68f),new Vector3(5.7f,.22f,1.35f),woodLight,bar);
        Block("Counter base trim",new Vector3(4.9f,.17f,2.2f),new Vector3(5.4f,.30f,.15f),trim,bar);
        Block("Backbar shelves background",new Vector3(4.9f,2.0f,5.63f),new Vector3(5.8f,3.3f,.35f),wood,bar);
        foreach(float y in new[]{1.14f,2.10f,3.05f}) Block("Liquor display shelf",new Vector3(4.9f,y,5.22f),new Vector3(5.65f,.17f,.78f),woodLight,bar);
        foreach(float x in new[]{2.6f,3.7f,4.8f,5.9f,7.0f}) {
            Cylinder("Bottles (stylized)",new Vector3(x,1.43f,5.0f),new Vector3(.18f,.46f,.18f),moss,bar);
            Cylinder("Bottle neck",new Vector3(x,1.74f,5.0f),new Vector3(.07f,.19f,.07f),trim,bar);
        }
        for(int i=0;i<4;i++) Stool(new Vector3(2.65f+i*1.45f,0,1.22f),wood,woodLight,bar);
        Prop("barrel",new Vector3(7.15f,0,4.35f),Quaternion.identity,1.0f,bar);
        Prop("barrel2",new Vector3(6.35f,0,4.55f),Quaternion.identity,.90f,bar);
        Prop("books",new Vector3(3.5f,3.18f,5.05f),Quaternion.identity,.65f,bar);
        Prop("scroll",new Vector3(5.3f,1.50f,2.72f),Quaternion.identity,.6f,bar);

        Transform dining = Group("03 - Dining Tables and Benches");
        Table(new Vector3(-4.9f,0,2.3f),wood,woodLight,dining);
        Table(new Vector3(-1.45f,0,2.3f),wood,woodLight,dining);
        Table(new Vector3(-4.9f,0,-2.0f),wood,woodLight,dining);
        Table(new Vector3(-1.45f,0,-2.0f),wood,woodLight,dining);
        for(int i=0;i<4;i++){
            Vector3 p=new Vector3(i%2==0?-4.9f:-1.45f,0,i<2?2.3f:-2f);
            Prop("cheese",p+new Vector3(-.30f,1.08f,.11f),Quaternion.identity,.63f,dining);
            Prop("meat",p+new Vector3(.32f,1.08f,-.10f),Quaternion.identity,.53f,dining);
            Cylinder("Tavern mug",p+new Vector3(.60f,1.15f,.38f),new Vector3(.19f,.24f,.19f),woodLight,dining);
        }
        // Communal hearth & rug.
        Transform hearth=Group("04 - Fireplace and Cozy Corner");
        Block("Fireplace stone base",new Vector3(-6.83f,.52f,4.55f),new Vector3(1.85f,1.04f,2.4f),stone,hearth);
        Block("Fireplace dark opening",new Vector3(-6.06f,.75f,4.55f),new Vector3(.13f,1.30f,1.62f),trim,hearth);
        Block("Mantel",new Vector3(-6.68f,1.62f,4.55f),new Vector3(2.2f,.24f,2.9f),wood,hearth);
        Block("Chimney",new Vector3(-7.18f,3.16f,4.55f),new Vector3(1.15f,3.0f,1.8f),stone2,hearth);
        Block("Glowing embers",new Vector3(-5.94f,.35f,4.55f),new Vector3(.16f,.23f,1.1f),warm,hearth);
        LightPoint("Firelight",new Vector3(-5.8f,1.05f,4.50f),new Color(1f,.39f,.15f),4f,5f,hearth);
        Block("Woven hearth rug",new Vector3(-5.60f,.135f,3.3f),new Vector3(2.5f,.025f,1.45f),carpet,hearth);
        Prop("pot",new Vector3(-5.68f,.20f,4.52f),Quaternion.identity,.9f,hearth);

        Transform storage=Group("05 - Storage and Atmosphere");
        foreach(Vector3 p in new[]{new Vector3(6.70f,0,-4.8f),new Vector3(7.3f,0,-4.25f),new Vector3(-6.85f,0,-4.8f)}) Prop("barrel",p,Quaternion.identity,.95f,storage);
        Prop("crate",new Vector3(5.4f,0,-4.8f),Quaternion.identity,1f,storage);
        Prop("sack",new Vector3(6f,0,-4.8f),Quaternion.identity,.9f,storage);
        Prop("basket",new Vector3(-7f,.2f,-3.7f),Quaternion.identity,.85f,storage);
        Prop("chest",new Vector3(-7f,0,-1.5f),Quaternion.Euler(0,90,0),1f,storage);
        Prop("banner",new Vector3(0,3.15f,5.48f),Quaternion.identity,1f,storage);
        foreach(Vector3 p in new[]{new Vector3(-5.45f,3.70f,.5f),new Vector3(.5f,3.70f,.5f),new Vector3(5.1f,3.70f,-.9f)}){
            Block("Hanging lantern support",p+new Vector3(0,.44f,0),new Vector3(.06f,.9f,.06f),metal,storage);
            Prop("lantern",p,Quaternion.identity,.65f,storage);
            LightPoint("Lantern glow",p+new Vector3(0,-.20f,0),new Color(1f,.68f,.34f),2.2f,5.2f,storage);
        }

        Transform stage=Group("06 - Minstrel Nook");
        Block("Tiny raised performance stage",new Vector3(3.3f,.24f,-4.3f),new Vector3(3.4f,.48f,2.1f),woodLight,stage);
        Block("Stage front edging",new Vector3(3.3f,.24f,-5.38f),new Vector3(3.5f,.48f,.14f),trim,stage);
        Prop("books",new Vector3(2.45f,.49f,-4.65f),Quaternion.identity,.58f,stage);
        Block("Noticeboard",new Vector3(2.3f,2.3f,5.6f),new Vector3(1.1f,1.0f,.15f),woodLight,bar);

        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.32f,.28f,.26f);
        RenderSettings.fog=true; RenderSettings.fogColor=new Color(.20f,.16f,.14f); RenderSettings.fogDensity=.009f;
        var sun=new GameObject("Soft daylight").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=.38f;sun.color=new Color(1f,.84f,.67f);sun.transform.rotation=Quaternion.Euler(47,-30,0);sun.shadows=LightShadows.Soft;
        var cam=new GameObject("Scene preview camera").AddComponent<Camera>();cam.transform.position=new Vector3(0,12,-17);cam.transform.rotation=Quaternion.LookRotation(new Vector3(0,1.4f,0)-cam.transform.position);cam.fieldOfView=57;cam.clearFlags=CameraClearFlags.Skybox;cam.tag="MainCamera";
        var listener=cam.gameObject.AddComponent<AudioListener>();
        Selection.activeGameObject=root.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
        string path=SceneFolder+"/Fairwind_Tavern.unity";
        EditorSceneManager.SaveScene(scene,path);
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(path));
        Debug.Log("Fairwind Tavern generated: "+path+". Note: the original SyntyStudios folder must be imported under Assets/.");
    }
    static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;string parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));}
    static Material Mat(string name,Color color,bool emission=false){if(mats.ContainsKey(name))return mats[name];string path=MatFolder+"/FT_"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}m.color=color;m.SetFloat("_Glossiness",.12f);if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*.8f);}EditorUtility.SetDirty(m);mats[name]=m;return m;}
    static Transform Group(string name){return new GameObject(name).transform.SetParentReturn(root);}
    static GameObject Block(string name,Vector3 pos,Vector3 scale,Material mat,Transform parent){GameObject go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent);go.transform.localPosition=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;return go;}
    static GameObject Cylinder(string name,Vector3 pos,Vector3 scale,Material mat,Transform parent){GameObject go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.transform.SetParent(parent);go.transform.localPosition=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;return go;}
    static void Stool(Vector3 p,Material dark,Material light,Transform parent){Block("Barstool seat",p+new Vector3(0,.69f,0),new Vector3(.52f,.14f,.52f),light,parent);foreach(float dx in new[]{-.19f,.19f})foreach(float dz in new[]{-.19f,.19f})Block("Stool leg",p+new Vector3(dx,.34f,dz),new Vector3(.10f,.68f,.10f),dark,parent);}
    static void Table(Vector3 p,Material dark,Material light,Transform parent){Block("Rectangular dining table",p+new Vector3(0,1.02f,0),new Vector3(2.35f,.18f,1.3f),light,parent);foreach(float x in new[]{-.93f,.93f})foreach(float z in new[]{-.45f,.45f})Block("Table leg",p+new Vector3(x,.48f,z),new Vector3(.17f,.97f,.17f),dark,parent);foreach(float z in new[]{-.98f,.98f}){Block("Bench seat",p+new Vector3(0,.54f,z),new Vector3(2.2f,.17f,.43f),light,parent);foreach(float x in new[]{-.85f,.85f})Block("Bench leg",p+new Vector3(x,.24f,z),new Vector3(.15f,.48f,.23f),dark,parent);}}
    static void LightPoint(string name,Vector3 p,Color color,float intensity,float range,Transform parent){var obj=new GameObject(name);obj.transform.SetParent(parent);obj.transform.localPosition=p;var l=obj.AddComponent<Light>();l.type=LightType.Point;l.intensity=intensity;l.range=range;l.color=color;l.shadows=LightShadows.None;}
    static void Prop(string key,Vector3 p,Quaternion rot,float scale,Transform parent){string path="Assets/"+sourcePrefabs[key];GameObject source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null){Debug.LogWarning("Missing optional Synty prefab: "+path);return;}GameObject obj=(GameObject)PrefabUtility.InstantiatePrefab(source);obj.name="Synty - "+key;obj.transform.SetParent(parent);obj.transform.localPosition=p;obj.transform.localRotation=rot;obj.transform.localScale=Vector3.one*scale;}
    static Transform SetParentReturn(this Transform child,Transform parent){child.SetParent(parent);return child;}
}
#endif
