using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class StaticCityBuilder
{
    const string CityPath = "Assets/Scenes/VirtualCity.unity";
    const string Art = "Assets/ThirdParty/Kenney/";
    const string Materials = "Assets/City/Materials/";
    static Transform roads, blocks, landscape, streetProps;
    static Material grass, sidewalk, path, soil, water, wood, metal, white, dark;
    static BoxCollider heroHouse, benchProbe;
    static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> Variants = new Dictionary<string, Material>();
    static int buildingCount, treeCount, roadCount, crossingCount;
    static readonly string[,] Zones = {
        {"Residential", "Station garden", "Station reserve", "Retail", "Offices"},
        {"Residential", "Residential", "Civic square", "Business district", "Services"},
        {"Residential", "Interactive house", "Central park", "Shops", "Offices"},
        {"Residential", "Residential", "Public building", "Industry", "Warehouses"},
        {"Residential", "Sports garden", "Service yard", "Materials depot", "Construction reserve"}
    };

    [MenuItem("VirtualCity/City/Build static city")]
    public static void Build()
    {
        // Never discard an unrelated unsaved scene.
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        { Debug.LogError("Save the currently edited scene before building the city."); return; }
        Models.Clear(); Variants.Clear();
        buildingCount = treeCount = roadCount = crossingCount = 0;
        Directory.CreateDirectory(Materials);
        AssetDatabase.Refresh();
        grass = Mat("Grass", new Color(0.35f, 0.53f, 0.31f));
        sidewalk = Mat("Sidewalk", new Color(0.65f, 0.65f, 0.59f));
        path = Mat("Park paving", new Color(0.76f, 0.67f, 0.51f));
        soil = Mat("Reserved earth", new Color(0.48f, 0.37f, 0.25f));
        water = Mat("Fountain water", new Color(0.19f, 0.54f, 0.65f));
        wood = Mat("Bench timber", new Color(0.43f, 0.25f, 0.13f));
        metal = Mat("Street metal", new Color(0.15f, 0.21f, 0.23f));
        white = Mat("Signs and markings", new Color(0.88f, 0.90f, 0.84f));
        dark = Mat("Rail reserve gravel", new Color(0.29f, 0.34f, 0.33f));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var city = new GameObject("VirtualCity | Static city 4-5");
        roads = Group("RoadNetwork", city.transform);
        blocks = Group("Blocks", city.transform);
        landscape = Group("Landscape", city.transform);
        streetProps = Group("Street furniture", city.transform);
        Box("Ground", new Vector3(0, -0.3f, 20), new Vector3(590, 0.5f, 650), grass, landscape);
        Box("North rail corridor reserve (no railway simulation)", new Vector3(0, 0, 300), new Vector3(560, 0.1f, 14), dark, landscape);
        BuildRoads();
        for (int row = 0; row < 5; row++)
            for (int col = 0; col < 5; col++) BuildBlock(row, col);
        AddLighting();
        AddPlayer(city.transform);
        AddBoundary();
        AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), CityPath))
            throw new Exception("City scene could not be saved");
        var output = Path.GetFullPath("../practical-04-05/city-verification");
        Directory.CreateDirectory(output);
        var audit = new StringBuilder();
        audit.AppendLine("Static city scene build (not a gameplay test)");
        audit.AppendLine("UTC: " + DateTime.UtcNow.ToString("O"));
        audit.AppendLine("Unity: " + Application.unityVersion);
        audit.AppendLine("Scene saved: " + CityPath);
        audit.AppendLine("Blocks: " + blocks.childCount + "; buildings: " + buildingCount + "; trees: " + treeCount);
        audit.AppendLine("Road tiles: " + roadCount + "; zebra crossing tiles: " + crossingCount);
        audit.AppendLine("Colliders: " + UnityEngine.Object.FindObjectsByType<Collider>().Length);
        audit.AppendLine("Building nominal model scale: 12; parcel footprint caps applied where necessary.");
        audit.AppendLine("Road tile footprint: 10x10m. Quarter pitch: 100m. Character: 1.8m; eye: 1.65m.");
        audit.AppendLine("All placements, geometry, material references and colliders are serialized in the scene.");
        audit.AppendLine("Gameplay verification: pending Play Mode run.");
        File.WriteAllText(Path.Combine(output, "scene-build.txt"), audit.ToString());
        Debug.Log("VIRTUALCITY_STATIC_CITY_SAVED\n" + audit);
        SceneView.lastActiveSceneView?.Frame(new Bounds(Vector3.zero, new Vector3(550, 80, 550)), false);
        EditorApplication.ExecuteMenuItem("Window/General/Game");
    }

    static void BuildRoads()
    {
        float[] lines = {-250, -150, -50, 50, 150, 250};
        foreach (float x in lines)
            foreach (float z in lines) Road("road-crossroad", new Vector3(x, 0, z), 0);
        foreach (float line in lines)
        {
            for (int segment = 0; segment < 5; segment++)
            {
                float start = lines[segment];
                for (int tile = 1; tile < 10; tile++)
                {
                    float p = start + tile * 10;
                    string model = tile == 1 || tile == 9 ? "road-crossing" : "road-straight";
                    Road(model, new Vector3(line, 0, p), 0);
                    Road(model, new Vector3(p, 0, line), 90);
                }
                // Sidewalk segments stop at the edge of each intersection; corner pads join them.
                float walkWidth = line == 50 ? 5 : 3;
                float offset = 5 + walkWidth / 2;
                foreach (float side in new[] {-1f, 1f})
                {
                    Box("Sidewalk N-S", new Vector3(line + side * offset, 0.065f, start + 50), new Vector3(walkWidth, 0.17f, 90), sidewalk, roads);
                    Box("Sidewalk E-W", new Vector3(start + 50, 0.065f, line + side * offset), new Vector3(90, 0.17f, walkWidth), sidewalk, roads);
                    Box("Green verge N-S", new Vector3(line + side * (6 + walkWidth), 0.025f, start + 50), new Vector3(2, 0.09f, 90), grass, landscape);
                    Box("Green verge E-W", new Vector3(start + 50, 0.025f, line + side * (6 + walkWidth)), new Vector3(90, 0.09f, 2), grass, landscape);
                    float lampAlong = start + (side > 0 ? 30 : 70);
                    var lamp1 = Model("Roads", "light-curved", new Vector3(line + side * (5 + walkWidth - 0.5f), 0.15f, lampAlong), 0, streetProps, 7.5f, true);
                    lamp1.transform.rotation = Quaternion.Euler(0, side > 0 ? 270 : 90, 0);
                    Solid(lamp1);
                    var lamp2 = Model("Roads", "light-curved", new Vector3(lampAlong, 0.15f, line + side * (5 + walkWidth - 0.5f)), 0, streetProps, 7.5f, true);
                    lamp2.transform.rotation = Quaternion.Euler(0, side > 0 ? 0 : 180, 0);
                    Solid(lamp2);
                }
            }
            Road("road-end", new Vector3(line, 0, -260), 0);
            Road("road-end", new Vector3(line, 0, 260), 180);
            Road("road-end", new Vector3(-260, 0, line), 90);
            Road("road-end", new Vector3(260, 0, line), 270);
        }
        foreach (float x in lines)
            foreach (float z in lines)
                foreach (float sx in new[] {-1f, 1f})
                    foreach (float sz in new[] {-1f, 1f})
                    {
                        float wx = x == 50 ? 5 : 3, wz = z == 50 ? 5 : 3;
                        Box("Sidewalk intersection corner", new Vector3(x + sx * (5 + wx / 2), 0.065f, z + sz * (5 + wz / 2)), new Vector3(wx, 0.17f, wz), sidewalk, roads);
                    }
    }
    static void Road(string model, Vector3 position, float yaw)
    {
        var go = Instance("Roads", model, roads);
        go.name = "RoadTile_" + model;
        go.transform.localScale = Vector3.one * 10;
        // Kenney straight/crossing tiles run along local X, whereas our reference direction is Z.
        go.transform.rotation = Quaternion.Euler(0, yaw + (model == "road-crossroad" ? 0 : 90), 0);
        var bounds = WorldBounds(go);
        go.transform.position += position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
        { var collider = filter.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = filter.sharedMesh; }
        Static(go);
        roadCount++;
        if (model == "road-crossing") crossingCount++;
    }

    static void BuildBlock(int row, int col)
    {
        string id = ((char)('A' + row)).ToString() + (col + 1);
        float x = -200 + col * 100, z = 200 - row * 100;
        string zone = Zones[row, col];
        var parent = Group(id + " | " + zone, blocks);
        parent.position = new Vector3(x, 0, z);
        // Exact land edges meet the 20m street corridors, or the 24m boulevard reserves.
        float left = x - 40 + (col == 3 ? 2 : 0), right = x + 40 - (col == 2 ? 2 : 0);
        float bottom = z - 40 + (row == 1 ? 2 : 0), top = z + 40 - (row == 2 ? 2 : 0);
        bool industrial = zone == "Industry" || zone == "Warehouses" || zone == "Services" || zone == "Service yard" || zone == "Materials depot";
        Box(id + " land", new Vector3((left + right) / 2, 0.015f, (bottom + top) / 2), new Vector3(right-left, 0.08f, top-bottom), industrial ? sidewalk : grass, parent);
        Sign(id, zone, new Vector3(x - 31, 0.06f, z - 34), parent);
        if (zone == "Residential")
        {
            for (int side = 0; side < 2; side++)
                for (int n = 0; n < 3; n++)
                {
                    int index = (row * 7 + col * 3 + side * 4 + n) % 21;
                    Building("Suburban", "building-type-" + (char)('a' + index), new Vector3(x + (side == 0 ? -22 : 22), 0.08f, z + (n-1)*23), side == 0 ? 90 : 270, 24, parent, index % 4);
                    Box("House approach", new Vector3(x + (side == 0 ? -33 : 33), 0.06f, z + (n-1)*23), new Vector3(14, 0.04f, 2.4f), path, parent);
                }
            Box("Shared garden path", new Vector3(x, 0.065f, z), new Vector3(3, 0.05f, 80), path, parent);
        }
        else if (zone == "Interactive house")
        {
            var home = Building("Suburban", "building-type-a", new Vector3(x, 0.08f, z), 0, 25, parent, 0);
            home.name = "C2_InteractiveHouse_Exterior";
            heroHouse = home.GetComponent<BoxCollider>();
            Building("Suburban", "building-type-g", new Vector3(x-24, 0.08f, z+22), 90, 20, parent, 1);
            Building("Suburban", "building-type-p", new Vector3(x+24, 0.08f, z+22), 270, 20, parent, 2);
            Box("Future portal approach (no portal yet)", new Vector3(x, 0.07f, z-27), new Vector3(3.2f, 0.06f, 26), path, parent);
            Sign("ДОМ", "Резерв интерактивного дома", new Vector3(x+6, 0.08f, z-31), parent);
        }
        else if (zone == "Station reserve")
        {
            Box("Station forecourt", new Vector3(x, 0.06f, z), new Vector3(70, 0.12f, 72), path, parent);
            Box("Reserved platform footprint", new Vector3(x, 0.16f, z+25), new Vector3(60, 0.2f, 12), sidewalk, parent);
            Box("Station hall footprint", new Vector3(x, 0.14f, z+7), new Vector3(24, 0.15f, 12), dark, parent);
            Sign("СТАНЦИЯ", "Резерв для практики 6–7", new Vector3(x, 0.08f, z-12), parent);
            for (int i = -1; i <= 1; i++) Bench(new Vector3(x+i*15, 0.18f, z-22), 0, parent);
        }
        else if (zone == "Construction reserve")
        {
            Box("Reserved dig zone 30x30m", new Vector3(x, 0.06f, z), new Vector3(30, 0.13f, 30), soil, parent);
            Box("Site access", new Vector3(x, 0.065f, z-28), new Vector3(9, 0.14f, 25), soil, parent);
            for (int i = -3; i <= 3; i++)
            {
                Fence(new Vector3(x+i*10, 0.08f, z+35), 0, parent);
                if (Mathf.Abs(i) > 0) Fence(new Vector3(x+i*10, 0.08f, z-35), 0, parent);
                Fence(new Vector3(x-35, 0.08f, z+i*10), 90, parent);
                Fence(new Vector3(x+35, 0.08f, z+i*10), 90, parent);
            }
            Sign("СТРОЙПЛОЩАДКА", "Резерв 12–16 / въезд с юга", new Vector3(x+10, 0.08f, z-34), parent);
            for (int i=0; i<4; i++) { var cone=Model("Roads", "construction-cone", new Vector3(x-6,0.08f,z-31+i*3),0,parent,0.7f,true); Solid(cone); }
        }
        else if (zone.Contains("garden") || zone.Contains("park") || zone == "Civic square")
        {
            Box("Park path N-S", new Vector3(x, 0.065f, z), new Vector3(5, 0.06f, 80), path, parent);
            Box("Park path E-W", new Vector3(x, 0.065f, z), new Vector3(80, 0.06f, 5), path, parent);
            if (zone == "Central park" || zone == "Civic square")
            {
                Box("Plaza", new Vector3(x, 0.08f, z), new Vector3(21, 0.08f, 21), sidewalk, parent);
                var basin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                basin.name = "Static fountain basin"; basin.transform.SetParent(parent, true);
                basin.transform.position = new Vector3(x,0.36f,z); basin.transform.localScale = new Vector3(6,0.3f,6);
                basin.GetComponent<Renderer>().sharedMaterial = sidewalk; Static(basin);
                var surface = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                surface.name = "Static water surface"; surface.transform.SetParent(parent,true);
                surface.transform.position = new Vector3(x,0.66f,z); surface.transform.localScale = new Vector3(5.5f,0.015f,5.5f);
                surface.GetComponent<Renderer>().sharedMaterial = water; UnityEngine.Object.DestroyImmediate(surface.GetComponent<Collider>()); Static(surface);
            }
            for (int a=-1;a<=1;a+=2) for (int b=-1;b<=1;b+=2)
            {
                Bench(new Vector3(x+a*12,0.09f,z+b*14), a>0?270:90,parent);
                for (int n=0;n<3;n++) Tree(new Vector3(x+a*(20+n*6),0.08f,z+b*(19+n*5)),parent, row+col+n);
            }
            if (zone == "Central park") benchProbe = Bench(new Vector3(x+5,0.1f,z-16),90,parent).GetComponent<BoxCollider>();
        }
        else if (industrial)
        {
            for (int i=0;i<4;i++)
                Building("Industrial", "building-"+(char)('a'+(row*5+col*3+i*4)%20), new Vector3(x+(i%2==0?-20:20),0.08f,z+(i<2?-20:20)),i<2?0:180,32,parent,(col+i)%4);
            if (zone == "Materials depot" || zone == "Warehouses")
                for (int i=0;i<3;i++) { var container=Model("Industrial","shipping-container-"+(char)('a'+i),new Vector3(x-13+i*13,0.08f,z),0,parent,5,false);Solid(container); }
        }
        else
        {
            bool publicBuilding = zone == "Public building";
            if (publicBuilding)
            {
                Building("Commercial", "building-j", new Vector3(x,0.08f,z+8),0,34,parent,2);
                Box("Public forecourt",new Vector3(x,0.07f,z-23),new Vector3(45,0.08f,24),path,parent);
            }
            else
            {
                for (int i=0;i<8;i++)
                {
                    Vector2[] lots={new Vector2(-24,-24),new Vector2(0,-24),new Vector2(24,-24),new Vector2(-24,0),new Vector2(24,0),new Vector2(-24,24),new Vector2(0,24),new Vector2(24,24)};
                    var lot=lots[i]; float yaw=lot.y==-24?0:lot.y==24?180:lot.x<0?90:270;
                    string model="building-"+(char)('a'+(row*7+col*3+i)%14);
                    if(zone=="Business district" && (i==3||i==4)) model="building-skyscraper-"+(char)('a'+i%4);
                    Building("Commercial",model,new Vector3(x+lot.x,0.08f,z+lot.y),yaw,21,parent,(i+col)%3);
                }
                Box("Inner plaza",new Vector3(x,0.07f,z),new Vector3(18,0.08f,18),path,parent);
            }
        }
        if (zone != "Construction reserve" && zone != "Station reserve")
        {
            foreach (var p in new[] {new Vector2(-34,-34),new Vector2(34,-34),new Vector2(-34,34),new Vector2(34,34)})
                Tree(new Vector3(x+p.x,0.08f,z+p.y),parent,row+col);
        }
    }

    static GameObject Building(string pack,string model,Vector3 position,float yaw,float footprint,Transform parent,int variation)
    {
        var go=Instance(pack,model,parent);
        var bounds=WorldBounds(go);
        float factor=Mathf.Min(12,footprint/Mathf.Max(bounds.size.x,bounds.size.z));
        go.transform.localScale=Vector3.one*factor; go.transform.rotation=Quaternion.Euler(0,yaw,0);
        bounds=WorldBounds(go); go.transform.position+=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        if(variation>0) ApplyVariation(go,pack,variation);
        Solid(go); Static(go); buildingCount++; return go;
    }
    static void ApplyVariation(GameObject go,string pack,int index)
    {
        string key=pack+index;
        if(!Variants.TryGetValue(key,out var material))
        {
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+pack+"/Models/Textures/Variations/variation-"+(char)('a'+(index-1)%3)+".png");
            if(texture==null)return;
            string materialPath=Materials+key+".mat";
            material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetTexture("_BaseMap",texture);material.SetFloat("_Smoothness",0.15f);AssetDatabase.CreateAsset(material,materialPath);}
            Variants[key]=material;
        }
        foreach(var renderer in go.GetComponentsInChildren<Renderer>()) renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>material).ToArray();
    }
    static void Tree(Vector3 position,Transform parent,int seed)
    {
        string[] names={"tree_oak","tree_default","tree_detailed","tree_pineRoundB","tree_small"};
        var go=Model("Nature",names[Math.Abs(seed)%names.Length],position,seed*37,parent,6.5f+Math.Abs(seed)%4,true);
        var trunk=go.AddComponent<CapsuleCollider>();
        float scale=go.transform.localScale.x;
        trunk.center=new Vector3(0,1.4f/scale,0);trunk.radius=0.28f/scale;trunk.height=2.8f/scale;
        Static(go);treeCount++;
    }
    static void Fence(Vector3 position,float yaw,Transform parent)
    {
        var go=Model("Roads","construction-fence",position,yaw,parent,1.8f,true);
        var size=WorldBounds(go).size;
        // Uniform fence panels fill each 10m bay, with a small post overlap only.
        var s=go.transform.localScale;
        if(yaw==0)s.x*=10/size.x;else s.x*=10/size.z;
        go.transform.localScale=s;Solid(go);Static(go);
    }
    static GameObject Bench(Vector3 position,float yaw,Transform parent)
    {
        var go=new GameObject("Park bench");go.transform.SetParent(parent,true);
        Box("Seat",new Vector3(0,0.48f,0),new Vector3(2.2f,0.12f,0.58f),wood,go.transform,false);
        Box("Back",new Vector3(0,0.83f,0.27f),new Vector3(2.2f,0.55f,0.1f),wood,go.transform,false);
        foreach(float side in new[]{-0.8f,0.8f}) Box("Leg",new Vector3(side,0.24f,0),new Vector3(0.12f,0.48f,0.5f),metal,go.transform,false);
        go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));Solid(go);Static(go);return go;
    }
    static void Sign(string code,string text,Vector3 position,Transform parent)
    {
        var sign=new GameObject("District sign "+code);sign.transform.SetParent(parent,true);
        Box("Post",new Vector3(0,0.9f,0),new Vector3(0.12f,1.8f,0.12f),metal,sign.transform);
        Box("Board",new Vector3(0,1.65f,0),new Vector3(3.8f,0.65f,0.13f),white,sign.transform);
        var label=new GameObject("Label");label.transform.SetParent(sign.transform,false);label.transform.localPosition=new Vector3(0,1.65f,-0.076f);
        label.transform.localRotation=Quaternion.identity;
        var mesh=label.AddComponent<TextMesh>();mesh.text=code+"\n"+text;mesh.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");mesh.fontSize=48;mesh.characterSize=0.045f;mesh.anchor=TextAnchor.MiddleCenter;mesh.alignment=TextAlignment.Center;mesh.color=new Color(0.1f,0.18f,0.2f);
        label.GetComponent<MeshRenderer>().sharedMaterial=mesh.font.material;
        sign.transform.position=position;Static(sign);
    }
    static void AddLighting()
    {
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(0.65f,0.73f,0.83f);
        RenderSettings.ambientEquatorColor=new Color(0.52f,0.57f,0.59f);
        RenderSettings.ambientGroundColor=new Color(0.32f,0.36f,0.34f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=new Color(0.68f,0.78f,0.85f);RenderSettings.fogStartDistance=420;RenderSettings.fogEndDistance=950;
        var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.color=new Color(1,0.94f,0.84f);sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-25,0);RenderSettings.sun=sun;
    }
    static void AddPlayer(Transform parent)
    {
        var systems=Group("Player and cameras",parent);
        var player=new GameObject("First person (1.8m)");player.transform.SetParent(systems,true);player.transform.position=new Vector3(-143.5f,0.5f,-30);
        var body=player.AddComponent<CharacterController>();body.height=1.8f;body.radius=0.32f;body.center=new Vector3(0,0.9f,0);body.skinWidth=0.04f;body.stepOffset=0.35f;body.slopeLimit=50;body.minMoveDistance=0;
        var camera=new GameObject("First person camera (eye 1.65m)").AddComponent<Camera>();camera.transform.SetParent(player.transform,false);camera.transform.localPosition=new Vector3(0,1.65f,0);camera.tag="MainCamera";camera.nearClipPlane=0.06f;camera.farClipPlane=800;camera.fieldOfView=70;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=RenderSettings.fogColor;camera.gameObject.AddComponent<AudioListener>();camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        var overview=new GameObject("Overview camera").AddComponent<Camera>();overview.transform.SetParent(systems,true);overview.transform.position=new Vector3(410,470,-510);overview.transform.LookAt(new Vector3(0,0,20));overview.orthographic=false;overview.fieldOfView=50;overview.farClipPlane=1700;overview.nearClipPlane=1;overview.backgroundColor=RenderSettings.fogColor;overview.clearFlags=CameraClearFlags.SolidColor;overview.GetUniversalAdditionalCameraData().renderPostProcessing=false;overview.enabled=false;
        var controller=player.AddComponent<CityWalkController>();controller.walkingCamera=camera;controller.overviewCamera=overview;
        var verifier=systems.gameObject.AddComponent<CityVerification>();verifier.player=controller;verifier.houseProbe=heroHouse;verifier.benchProbe=benchProbe;verifier.roadRoot=roads;verifier.blockRoot=blocks;
    }
    static void AddBoundary()
    {
        foreach(float x in new[]{-292f,292f})Box("World boundary",new Vector3(x,1,20),new Vector3(1,3,650),grass,landscape);
        foreach(float z in new[]{-303f,343f})Box("World boundary",new Vector3(0,1,z),new Vector3(585,3,1),grass,landscape);
    }
    static Transform Group(string name,Transform parent){var go=new GameObject(name);go.transform.SetParent(parent,false);return go.transform;}
    static Material Mat(string name,Color color)
    {
        string path=Materials+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
        material.color=color;material.SetFloat("_Smoothness",0.12f);return material;
    }
    static GameObject Instance(string pack,string name,Transform parent)
    {
        string path=Art+pack+"/Models/"+name+".fbx";
        if(!Models.TryGetValue(path,out var source)){source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null)throw new Exception("Missing model: "+path);Models[path]=source;}
        var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.transform.SetParent(parent,true);return go;
    }
    static GameObject Model(string pack,string name,Vector3 position,float yaw,Transform parent,float size,bool height)
    {
        var go=Instance(pack,name,parent);var bounds=WorldBounds(go);
        go.transform.localScale=Vector3.one*(size/(height?bounds.size.y:Mathf.Max(bounds.size.x,bounds.size.z)));
        go.transform.rotation=Quaternion.Euler(0,yaw,0);bounds=WorldBounds(go);
        go.transform.position+=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);Static(go);return go;
    }
    static Bounds WorldBounds(GameObject go)
    {var renderers=go.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);return bounds;}
    static BoxCollider Solid(GameObject go)
    {
        var collider=go.AddComponent<BoxCollider>();bool started=false;var bounds=new Bounds();
        foreach(var filter in go.GetComponentsInChildren<MeshFilter>())
        {
            var b=filter.sharedMesh.bounds;
            foreach(float x in new[]{b.min.x,b.max.x})foreach(float y in new[]{b.min.y,b.max.y})foreach(float z in new[]{b.min.z,b.max.z})
            {var p=go.transform.InverseTransformPoint(filter.transform.TransformPoint(new Vector3(x,y,z)));if(!started){bounds=new Bounds(p,Vector3.zero);started=true;}else bounds.Encapsulate(p);}
        }
        collider.center=bounds.center;collider.size=bounds.size;return collider;
    }
    static GameObject Box(string name,Vector3 center,Vector3 size,Material material,Transform parent,bool collision=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,true);go.transform.position=center;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;
        if(!collision)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());Static(go);return go;
    }
    static void Static(GameObject go)
    {foreach(var t in go.GetComponentsInChildren<Transform>())GameObjectUtility.SetStaticEditorFlags(t.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccluderStatic|StaticEditorFlags.OccludeeStatic);}

    [MenuItem("VirtualCity/City/Open saved city")]
    public static void Open()
    {
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){Debug.LogError("Save current scene first.");return;}
        EditorSceneManager.OpenScene(CityPath);EditorApplication.ExecuteMenuItem("Window/General/Game");
    }
    [MenuItem("VirtualCity/City/Run Play Mode verification")]
    public static void Verify()
    {
        if(!EditorApplication.isPlaying){Debug.LogError("Enter Play Mode first.");return;}
        ShaderUtil.allowAsyncCompilation = false;
        UnityEngine.Object.FindAnyObjectByType<CityVerification>().Begin();
    }

    [MenuItem("VirtualCity/City/Save perspective overview camera")]
    public static void SaveOverviewCamera()
    {
        if(EditorApplication.isPlaying){Debug.LogError("Stop Play Mode before saving camera settings.");return;}
        var camera=UnityEngine.Object.FindAnyObjectByType<CityWalkController>().overviewCamera;
        camera.orthographic=false;camera.fieldOfView=50;
        EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
        EditorSceneManager.SaveScene(camera.gameObject.scene);
    }
    [MenuItem("VirtualCity/City/Capture overview evidence")]
    public static void CaptureOverview()
    {
        if(!EditorApplication.isPlaying){Debug.LogError("Enter Play Mode first.");return;}
        ShaderUtil.allowAsyncCompilation=false;
        var verifier=UnityEngine.Object.FindAnyObjectByType<CityVerification>();
        verifier.StartCoroutine(verifier.CaptureOverviewOnly());
    }
    [MenuItem("VirtualCity/City/Verify input in Play Mode")]
    public static void VerifyInput()
    {
        if(!EditorApplication.isPlaying){Debug.LogError("Enter Play Mode first.");return;}
        var verifier=UnityEngine.Object.FindAnyObjectByType<CityVerification>();
        verifier.StartCoroutine(verifier.CheckInput());
    }
}
