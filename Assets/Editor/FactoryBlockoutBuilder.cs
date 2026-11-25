using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Builds the factory blockout: grey-box materials, prefabs for every machine, the teddy's toy data,
// and the FactoryBlockout scene (hall, expansion hall, managers, UI, camera and the player from SampleScene).
// Tools > Toy Factory > Build Blockout (Prefabs + Scene). Running it again rebuilds everything in Assets/Factory
// and the scene, so don't hand-edit those prefabs until the design pass replaces them.
public static class FactoryBlockoutBuilder
{
    const string Root = "Assets/Factory";
    const string MatDir = Root + "/Materials";
    const string PrefabDir = Root + "/Prefabs";
    const string ToyDir = Root + "/Toys";
    const string ScenePath = "Assets/Scenes/FactoryBlockout.unity";
    const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    const string BoxPrefabPath = "Assets/Prefabs/Box.prefab";
    const string TeddyPrefabPath = "Assets/Prefabs/Teddy-Bear.prefab";

    const float Cell = 2.5f;
    static readonly RectInt HallA = new RectInt(0, 0, 16, 12);
    static readonly RectInt HallB = new RectInt(16, 0, 12, 12);

    static Font font;

    [MenuItem("Tools/Toy Factory/Build Blockout (Prefabs + Scene)")]
    public static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static string Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureLayer(FactoryLayers.ItemsName);
        EnsureLayer(FactoryLayers.PlayerName);
        foreach (string dir in new[] { Root, MatDir, PrefabDir, ToyDir })
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));

        // ---------- Materials ----------
        var floor = Mat("Floor", new Color(0.78f, 0.78f, 0.8f));
        floor.SetTexture("_BaseMap", GridTexture());
        floor.SetTextureScale("_BaseMap", new Vector2(HallA.width + HallB.width, HallA.height));
        var wall = Mat("Wall", new Color(0.55f, 0.57f, 0.62f));
        var belt = Mat("Belt", new Color(0.18f, 0.18f, 0.2f));
        var arrow = Mat("Belt Arrow", new Color(1f, 0.8f, 0.15f));
        var metal = Mat("Metal", new Color(0.42f, 0.44f, 0.48f));
        var lamp = Mat("Lamp", Color.white);
        var splitterMat = Mat("Splitter", new Color(0.25f, 0.5f, 0.95f));
        var mergerMat = Mat("Merger", new Color(0.2f, 0.8f, 0.85f));
        var scannerMat = Mat("Scanner", new Color(0.65f, 0.35f, 0.9f));
        var sorterMat = Mat("Sorter", new Color(0.95f, 0.55f, 0.15f));
        var shippingMat = Mat("Shipping", new Color(0.3f, 0.75f, 0.35f));
        var shredderMat = Mat("Shredder", new Color(0.6f, 0.18f, 0.16f));
        var dark = Mat("Dark", new Color(0.08f, 0.08f, 0.09f));
        var chuteMat = Mat("Chute", new Color(0.45f, 0.55f, 0.7f));
        var binMat = Mat("Bin", new Color(0.3f, 0.32f, 0.36f));
        var boxerMat = Mat("Boxer", new Color(0.15f, 0.6f, 0.55f));
        var cardboard = Mat("Cardboard", new Color(0.78f, 0.6f, 0.38f));
        var ghostOk = Mat("Ghost Valid", new Color(0.2f, 1f, 0.35f, 0.4f), transparent: true);
        var ghostBad = Mat("Ghost Invalid", new Color(1f, 0.2f, 0.2f, 0.4f), transparent: true);

        // ---------- Toy data ----------
        ToyDefinition teddy = TeddyDefinition();

        // ---------- Prefabs ----------
        var boxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabPath).GetComponent<Box>();
        var lever = LeverPrefab(metal, dark, lamp);
        var splitter = MachinePrefab<Splitter>("Splitter", "SPLIT", splitterMat, dark);
        var merger = MachinePrefab<Merger>("Merger", "MERGE", mergerMat, dark);
        var scanner = MachinePrefab<Scanner>("Scanner", "SCAN", scannerMat, dark);
        var sorter = MachinePrefab<Sorter>("Sorter", "SORT", sorterMat, dark);
        var shipping = ShippingPrefab(shippingMat, dark);
        var shredder = ShredderPrefab(shredderMat, dark);
        var bin = BinPrefab(binMat);
        var chute = ChutePrefab(chuteMat, dark, bin, teddy);
        var boxer = BoxerPrefab(boxerMat, arrow, boxPrefab);

        // ---------- Scene ----------
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.56f, 0.6f);

        // Floor and walls (hall A + hall B, with a wall between them that goes when you buy the expansion)
        var building = new GameObject("Factory Building").transform;
        // The walls go up past the camera, so you're inside a factory hall (and nothing gets over them)
        float width = (HallA.width + HallB.width) * Cell, depth = HallA.height * Cell, wallH = 45f, wallT = 0.6f;
        Cube("Floor", building, new Vector3(width / 2f, -0.25f, depth / 2f), new Vector3(width, 0.5f, depth), floor, true);
        Cube("Wall South (front)", building, new Vector3(width / 2f, wallH / 2f, -wallT / 2f), new Vector3(width + wallT * 2f, wallH, wallT), wall, true);
        Cube("Wall North (back)", building, new Vector3(width / 2f, wallH / 2f, depth + wallT / 2f), new Vector3(width + wallT * 2f, wallH, wallT), wall, true);
        Cube("Wall West", building, new Vector3(-wallT / 2f, wallH / 2f, depth / 2f), new Vector3(wallT, wallH, depth), wall, true);
        Cube("Wall East", building, new Vector3(width + wallT / 2f, wallH / 2f, depth / 2f), new Vector3(wallT, wallH, depth), wall, true);
        var divider = Cube("Wall Between Halls (removed by the expansion)", building, new Vector3(HallA.width * Cell, wallH / 2f, depth / 2f), new Vector3(wallT, wallH, depth), wall, true);
        foreach (Renderer r in building.GetComponentsInChildren<Renderer>())
            if (r.name.StartsWith("Wall")) r.shadowCastingMode = ShadowCastingMode.Off;   // tall walls would darken the whole floor

        // Managers
        var factory = new GameObject("Factory");
        var grid = factory.AddComponent<FactoryGrid>();
        SetGrid(grid, divider);
        factory.AddComponent<Economy>();
        var shop = factory.AddComponent<Shop>();
        var conveyors = factory.AddComponent<ConveyorSystem>();
        Set(conveyors, "beltMaterial", belt);
        Set(conveyors, "arrowMaterial", arrow);
        Set(conveyors, "leverPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Conveyor Lever.prefab").GetComponent<ConveyorLever>());
        var build = factory.AddComponent<BuildController>();
        Set(build, "ghostValid", ghostOk);
        Set(build, "ghostInvalid", ghostBad);

        SetShop(shop, splitter, merger, scanner, sorter, shipping, shredder, boxer, chute);

        // Box pile in the corner (cell 0, 11)
        // (Reload: opening the new scene let go of the earlier reference)
        var pile = BoxPileObject(cardboard, AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabPath).GetComponent<Box>(), new Vector2Int(0, 11));

        var start = factory.AddComponent<FactoryStart>();
        Set(start, "chutePrefab", chute);
        SetV2(start, "chuteCell", new Vector2Int(2, 11));
        SetEnum(start, "chuteFacing", (int)Dir.South);
        SetV2(start, "conveyorFrom", new Vector2Int(4, 8));
        SetV2(start, "conveyorTo", new Vector2Int(12, 8));
        Set(start, "shippingPrefab", shipping);
        Set(start, "shredderPrefab", shredder);
        SetV2(start, "shredderCell", new Vector2Int(2, 7));
        Set(start, "boxPile", pile);

        // UI
        var uiGo = new GameObject("Factory UI");
        var doc = uiGo.AddComponent<UIDocument>();
        doc.panelSettings = FactoryPanelSettings();
        uiGo.AddComponent<FactoryUI>();

        // Camera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 300f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.12f, 0.14f);
        camGo.AddComponent<AudioListener>();
        var factoryCam = camGo.AddComponent<FactoryCamera>();
        Set(build, "cam", cam);

        // Player (copied from SampleScene, switched to the factory controls)
        GameObject player = CopyPlayer(scene);
        if (player != null)
        {
            player.transform.position = new Vector3(7.5f * Cell, 0.05f, 5.5f * Cell);
            player.transform.rotation = Quaternion.identity;
            Set(factoryCam, "target", player.transform);
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettingsFirst(ScenePath);
        AssetDatabase.SaveAssets();
        return player != null ? "Built " + ScenePath : "Built " + ScenePath + " (WARNING: no Player found in SampleScene)";
    }

    // UI scales with the screen (1920x1080 reference), so it's readable on any resolution
    static PanelSettings FactoryPanelSettings()
    {
        string path = Root + "/Factory Panel Settings.asset";
        var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
        if (ps == null)
        {
            ps = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(ps, path);
        }
        var old = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI Toolkit/PanelSettings.asset");
        if (old != null) ps.themeStyleSheet = old.themeStyleSheet;
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1920, 1080);
        ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        ps.match = 0.5f;
        EditorUtility.SetDirty(ps);
        return ps;
    }

    // ---------- Toy ----------

    static ToyDefinition TeddyDefinition()
    {
        string path = ToyDir + "/Teddy Bear.asset";
        var def = AssetDatabase.LoadAssetAtPath<ToyDefinition>(path);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<ToyDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }
        def.toyName = "Teddy Bear";
        def.value = 10f;
        def.weight = 1f;
        def.spawnWeight = 1f;
        def.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TeddyPrefabPath);
        def.goldenMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Gold.mat");
        // The 8 body parts: which bones, whether they can go missing, and where they sit on the toy check screen
        ToyDefinition.Part P(string n, string bones, bool missing, float x, float y, float w, float h) =>
            new ToyDefinition.Part { name = n, bones = bones, canGoMissing = missing, screenRect = new Rect(x, y, w, h) };
        def.parts = new[]
        {
            P("Head", "Neck,Ear.L,Ear.R", true, 0.35f, 0.07f, 0.30f, 0.19f),
            P("L ear", "Ear.L", true, 0.20f, 0.01f, 0.14f, 0.11f),
            P("R ear", "Ear.R", true, 0.66f, 0.01f, 0.14f, 0.11f),
            P("Body", "Spine-Upper,Spine-Lower", false, 0.32f, 0.29f, 0.36f, 0.36f),
            P("L arm", "Arm-Upper.L,Arm-Lower.L", true, 0.08f, 0.31f, 0.21f, 0.28f),
            P("R arm", "Arm-Upper.R,Arm-Lower.R", true, 0.71f, 0.31f, 0.21f, 0.28f),
            P("L leg", "Leg-Upper.L,Leg-Lower.L", true, 0.31f, 0.68f, 0.17f, 0.30f),
            P("R leg", "Leg-Upper.R,Leg-Lower.R", true, 0.52f, 0.68f, 0.17f, 0.30f),
        };
        EditorUtility.SetDirty(def);

        // The teddy prefab needs a Toy component that points at this
        var root = PrefabUtility.LoadPrefabContents(TeddyPrefabPath);
        var toy = root.GetComponent<Toy>() ?? root.AddComponent<Toy>();
        Set(toy, "definition", def);

        // Calmer ragdoll: limbs swing less far, lose speed faster and don't stretch away from the body
        foreach (var joint in root.GetComponentsInChildren<CharacterJoint>())
        {
            joint.enableProjection = true;
            joint.projectionDistance = 0.01f;
            joint.projectionAngle = 3f;
            joint.lowTwistLimit = new SoftJointLimit { limit = -15f };
            joint.highTwistLimit = new SoftJointLimit { limit = 15f };
            joint.swing1Limit = new SoftJointLimit { limit = 25f };
            joint.swing2Limit = new SoftJointLimit { limit = 25f };
        }
        foreach (var body in root.GetComponentsInChildren<Rigidbody>())
        {
            body.linearDamping = 0.6f;
            body.angularDamping = 4f;
            body.solverIterations = 25;
            body.solverVelocityIterations = 10;
        }
        PrefabUtility.SaveAsPrefabAsset(root, TeddyPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        return def;
    }

    // ---------- Prefabs ----------

    static ConveyorLever LeverPrefab(Material metal, Material dark, Material lamp)
    {
        var root = new GameObject("Conveyor Lever");
        var lever = root.AddComponent<ConveyorLever>();
        Cube("Base", root.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.7f, 0.5f, 0.7f), metal);
        var pivot = new GameObject("Handle").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = new Vector3(0f, 0.5f, 0f);
        Cube("Stick", pivot, new Vector3(0f, 0.6f, 0f), new Vector3(0.12f, 1.2f, 0.12f), dark);
        Cube("Knob", pivot, new Vector3(0f, 1.25f, 0f), new Vector3(0.3f, 0.3f, 0.3f), dark);
        var lampGo = Cube("Lamp", root.transform, new Vector3(0f, 0.55f, -0.3f), new Vector3(0.2f, 0.15f, 0.2f), lamp);
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.9f, 0f);
        col.size = new Vector3(0.9f, 1.8f, 0.9f);
        Set(lever, "handle", pivot);
        Set(lever, "lamp", lampGo.GetComponent<Renderer>());
        return Save(root, "Conveyor Lever").GetComponent<ConveyorLever>();
    }

    // An arch over the belt: two pillars and a beam with the machine's name
    static GameObject MachinePrefab<T>(string name, string label, Material body, Material dark) where T : ConveyorMachine
    {
        var root = new GameObject(name);
        var machine = root.AddComponent<T>();
        Set(machine, "displayName", name);
        float side = Cell * 0.42f;
        Cube("Pillar L", root.transform, new Vector3(-side, 1f, 0f), new Vector3(0.3f, 2f, Cell * 0.7f), body);
        Cube("Pillar R", root.transform, new Vector3(side, 1f, 0f), new Vector3(0.3f, 2f, Cell * 0.7f), body);
        Cube("Beam", root.transform, new Vector3(0f, 2.1f, 0f), new Vector3(side * 2f + 0.3f, 0.35f, Cell * 0.7f), body);
        Cube("Front Marker", root.transform, new Vector3(0f, 2.1f, Cell * 0.36f), new Vector3(0.5f, 0.2f, 0.1f), dark);
        Label(root.transform, label, new Vector3(0f, 2.3f, 0f), 0.09f);
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.25f, 0f);
        col.size = new Vector3(Cell * 0.95f, 2.5f, Cell * 0.75f);
        return Save(root, name);
    }

    static GameObject ShippingPrefab(Material body, Material dark)
    {
        var root = new GameObject("Shipping Point");
        var c = root.AddComponent<ShippingPoint>();
        Set(c, "displayName", "Shipping point");
        Cube("Body", root.transform, new Vector3(0f, 1.25f, 0f), new Vector3(Cell * 0.95f, 2.5f, Cell * 0.95f), body);
        Cube("Door", root.transform, new Vector3(0f, 0.8f, -Cell * 0.48f), new Vector3(Cell * 0.7f, 1.4f, 0.05f), dark);
        Label(root.transform, "SHIPPING", new Vector3(0f, 2.55f, 0f), 0.08f);
        AddBoxCollider(root, new Vector3(0f, 1.25f, 0f), new Vector3(Cell * 0.95f, 2.5f, Cell * 0.95f));
        return Save(root, "Shipping Point");
    }

    static GameObject ShredderPrefab(Material body, Material dark)
    {
        var root = new GameObject("Shredder");
        var c = root.AddComponent<ShredderMachine>();
        Set(c, "displayName", "Shredder");
        Cube("Body", root.transform, new Vector3(0f, 1f, 0f), new Vector3(Cell * 0.9f, 2f, Cell * 0.9f), body);
        Cube("Slot", root.transform, new Vector3(0f, 2.01f, 0f), new Vector3(Cell * 0.6f, 0.05f, Cell * 0.25f), dark);
        Label(root.transform, "SHREDDER", new Vector3(0f, 2.1f, -Cell * 0.3f), 0.07f);
        AddBoxCollider(root, new Vector3(0f, 1f, 0f), new Vector3(Cell * 0.9f, 2f, Cell * 0.9f));
        return Save(root, "Shredder");
    }

    static ChuteBin BinPrefab(Material body)
    {
        var root = new GameObject("Chute Bin");
        root.AddComponent<ChuteBin>();
        float s = Cell * 0.95f, h = 0.9f, t = 0.15f;
        Cube("Bottom", root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(s, 0.1f, s), body, true);
        Cube("Side N", root.transform, new Vector3(0f, h / 2f, s / 2f), new Vector3(s, h, t), body, true);
        Cube("Side S", root.transform, new Vector3(0f, h / 2f, -s / 2f), new Vector3(s, h, t), body, true);
        Cube("Side E", root.transform, new Vector3(s / 2f, h / 2f, 0f), new Vector3(t, h, s), body, true);
        Cube("Side W", root.transform, new Vector3(-s / 2f, h / 2f, 0f), new Vector3(t, h, s), body, true);
        return Save(root, "Chute Bin").GetComponent<ChuteBin>();
    }

    static GameObject ChutePrefab(Material body, Material dark, ChuteBin bin, ToyDefinition toy)
    {
        var root = new GameObject("Toy Chute");
        var chute = root.AddComponent<FactoryChute>();
        Set(chute, "displayName", "Toy chute");
        Set(chute, "binPrefab", bin);
        var so = new SerializedObject(chute);
        var toys = so.FindProperty("toys");
        toys.arraySize = 1;
        toys.GetArrayElementAtIndex(0).objectReferenceValue = toy;
        so.ApplyModifiedPropertiesWithoutUndo();

        Cube("Column", root.transform, new Vector3(0f, 3f, 0f), new Vector3(Cell * 0.8f, 6f, Cell * 0.8f), body);
        Cube("Arm", root.transform, new Vector3(0f, 5.4f, Cell * 0.6f), new Vector3(Cell * 0.5f, 0.6f, Cell * 1.1f), body);
        Cube("Mouth", root.transform, new Vector3(0f, 5.05f, Cell * 1f), new Vector3(Cell * 0.4f, 0.1f, Cell * 0.4f), dark);
        Label(root.transform, "TOYS", new Vector3(0f, 6.05f, 0f), 0.09f);
        AddBoxCollider(root, new Vector3(0f, 3f, 0f), new Vector3(Cell * 0.8f, 6f, Cell * 0.8f));
        return Save(root, "Toy Chute");
    }

    static GameObject BoxerPrefab(Material body, Material arrow, Box boxPrefab)
    {
        var root = new GameObject("Automatic Boxer");
        var boxer = root.AddComponent<AutoBoxer>();
        Set(boxer, "displayName", "Automatic boxer");
        Set(boxer, "boxPrefab", boxPrefab);
        Cube("Body", root.transform, new Vector3(0f, 1f, 0f), new Vector3(Cell * 0.9f, 2f, Cell * 0.9f), body);
        Cube("Output", root.transform, new Vector3(0f, 0.6f, Cell * 0.46f), new Vector3(Cell * 0.6f, 0.9f, 0.08f), arrow);
        Label(root.transform, "BOXER", new Vector3(0f, 2.05f, 0f), 0.08f);
        AddBoxCollider(root, new Vector3(0f, 1f, 0f), new Vector3(Cell * 0.9f, 2f, Cell * 0.9f));
        return Save(root, "Automatic Boxer");
    }

    static BoxPile BoxPileObject(Material cardboard, Box boxPrefab, Vector2Int cell)
    {
        var root = new GameObject("Box Pile");
        root.transform.position = new Vector3((cell.x + 0.5f) * Cell, 0f, (cell.y + 0.5f) * Cell);
        var pile = root.AddComponent<BoxPile>();
        Set(pile, "boxPrefab", boxPrefab);
        Cube("Box 1", root.transform, new Vector3(-0.4f, 0.5f, -0.3f), new Vector3(1.1f, 1f, 1.1f), cardboard);
        Cube("Box 2", root.transform, new Vector3(0.5f, 0.5f, 0.35f), new Vector3(1.1f, 1f, 1.1f), cardboard).transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
        Cube("Box 3", root.transform, new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 1f, 1.1f), cardboard).transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
        Label(root.transform, "BOXES", new Vector3(0f, 2.1f, 0f), 0.08f);
        AddBoxCollider(root, new Vector3(0f, 1f, 0f), new Vector3(Cell * 0.9f, 2f, Cell * 0.9f));
        return pile;
    }

    // ---------- Scene setup ----------

    static void SetGrid(FactoryGrid grid, GameObject divider)
    {
        var so = new SerializedObject(grid);
        so.FindProperty("cellSize").floatValue = Cell;
        so.FindProperty("origin").vector3Value = Vector3.zero;
        var areas = so.FindProperty("areas");
        areas.arraySize = 2;
        SetArea(areas.GetArrayElementAtIndex(0), "Hall", HallA, true, null);
        SetArea(areas.GetArrayElementAtIndex(1), "Expansion hall", HallB, false, divider);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArea(SerializedProperty a, string name, RectInt cells, bool unlocked, GameObject remove)
    {
        a.FindPropertyRelative("name").stringValue = name;
        a.FindPropertyRelative("cells").rectIntValue = cells;
        a.FindPropertyRelative("unlocked").boolValue = unlocked;
        var list = a.FindPropertyRelative("removeWhenUnlocked");
        list.arraySize = remove != null ? 1 : 0;
        if (remove != null) list.GetArrayElementAtIndex(0).objectReferenceValue = remove;
    }

    static void SetShop(Shop shop, GameObject splitter, GameObject merger, GameObject scanner, GameObject sorter,
                        GameObject shipping, GameObject shredder, GameObject boxer, GameObject chute)
    {
        var so = new SerializedObject(shop);
        var items = so.FindProperty("items");
        // stage 0 = in the store from the start; the next stages unlock one at a time (same stage = together)
        var defs = new List<(string id, string name, string desc, PlaceKind kind, float price, float bend, GameObject prefab, int stage, int max)>
        {
            ("conveyor", "Conveyor belt", "Click and drag from where it starts to where it ends.", PlaceKind.Conveyor, 5f, 8f, null, 0, 0),
            ("boxer", "Automatic boxer", "Goes on a chute's bin. Puts every toy in a box and sends it onto the belt it faces.", PlaceKind.AtChute, 400f, 0f, boxer, 1, 0),
            ("merger", "Merger", "Goes on a straight belt. Takes boxes in from the back, left and right and sends them out of the front.", PlaceKind.OnConveyor, 60f, 0f, merger, 1, 0),
            ("shipping", "Shipping point", "Boxes a belt brings here are sold.", PlaceKind.Building, 150f, 0f, shipping, 2, 0),
            ("splitter", "Splitter", "Goes on a straight belt. Sends boxes out of the front, left and right in turns.", PlaceKind.OnConveyor, 60f, 0f, splitter, 2, 0),
            ("scanner", "Scanner", "Goes on a straight belt. Stamps every box with its toy's quality. Doesn't sort.", PlaceKind.OnConveyor, 300f, 0f, scanner, 3, 0),
            ("sorter", "Sorter", "Goes on a straight belt. Sends boxes to its exits by their stamp; click it to choose per exit.", PlaceKind.OnConveyor, 500f, 0f, sorter, 4, 0),
            ("shredder", "Shredder", "Destroys what it gets: no money, no effect on satisfaction. Works by itself when a belt feeds it.", PlaceKind.Building, 600f, 0f, shredder, 5, 0),
            ("expansion", "Factory expansion", "Opens up the second hall.", PlaceKind.Expansion, 3000f, 0f, null, 6, 1),
            ("chute2", "Second toy chute", "Another chute that drops toys.", PlaceKind.Building, 2500f, 0f, chute, 7, 1),
        };
        items.arraySize = defs.Count;
        for (int i = 0; i < defs.Count; i++)
        {
            var e = items.GetArrayElementAtIndex(i);
            var d = defs[i];
            e.FindPropertyRelative("id").stringValue = d.id;
            e.FindPropertyRelative("displayName").stringValue = d.name;
            e.FindPropertyRelative("description").stringValue = d.desc;
            e.FindPropertyRelative("kind").enumValueIndex = (int)d.kind;
            e.FindPropertyRelative("price").floatValue = d.price;
            e.FindPropertyRelative("bendPrice").floatValue = d.bend;
            e.FindPropertyRelative("prefab").objectReferenceValue = d.prefab;
            e.FindPropertyRelative("unlockStage").intValue = d.stage;
            e.FindPropertyRelative("maxPurchases").intValue = d.max;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject CopyPlayer(Scene target)
    {
        Scene sample = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Additive);
        GameObject original = null;
        foreach (GameObject go in sample.GetRootGameObjects())
            if (go.CompareTag("Player")) original = go;

        GameObject player = null;
        if (original != null)
        {
            player = Object.Instantiate(original);
            player.name = "Player";
            SceneManager.MoveGameObjectToScene(player, target);
        }
        EditorSceneManager.CloseScene(sample, true);
        if (player == null) return null;

        // First-person / old pieces go; factory controls come in
        foreach (var c in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (c is UnityEngine.InputSystem.PlayerInput || c is PlayerController || c is GrabAndThrow
                || c is FirstPersonHeadFollow || c is HideHeadFirstPerson)
                Object.DestroyImmediate(c);
        }
        foreach (string childName in new[] { "InteractiveArea", "CameraTarget" })
        {
            Transform child = player.transform.Find(childName);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        var controller = player.AddComponent<FactoryPlayerController>();
        Set(controller, "actions", AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/PlayerInput.inputactions"));
        var hands = player.AddComponent<PlayerHands>();
        Transform hold = player.transform.Find("HoldPoint");
        if (hold == null)
        {
            hold = new GameObject("HoldPoint").transform;
            hold.SetParent(player.transform, false);
            hold.localPosition = new Vector3(0f, 0.9f, 0.75f);
        }
        Set(hands, "holdPoint", hold);
        return player;
    }

    // Adds a physics layer (Project Settings > Tags and Layers) if it isn't there yet
    static void EnsureLayer(string layerName)
    {
        if (LayerMask.NameToLayer(layerName) >= 0) return;
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            var layer = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = layerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
        }
        Debug.LogError("FactoryBlockoutBuilder: no free layer for " + layerName);
    }

    static void AddToBuildSettingsFirst(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == path);
        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ---------- Helpers ----------

    static Material Mat(string name, Color colour, bool transparent = false)
    {
        string path = $"{MatDir}/{name}.mat";
        var shader = Shader.Find(transparent ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetColor("_BaseColor", colour);
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
        }
        else if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // One cell of floor: light with a thin darker border, tiled once per cell
    static Texture2D GridTexture()
    {
        string path = MatDir + "/Grid Cell.png";
        if (!File.Exists(path))
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool line = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                    px[y * size + x] = line ? new Color(0.55f, 0.56f, 0.6f) : new Color(0.9f, 0.9f, 0.92f);
                }
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static GameObject Cube(string name, Transform parent, Vector3 localPos, Vector3 size, Material m, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static void AddBoxCollider(GameObject go, Vector3 center, Vector3 size)
    {
        var col = go.AddComponent<BoxCollider>();
        col.center = center;
        col.size = size;
    }

    // A flat text lying on top of a machine, readable from the camera above
    static void Label(Transform parent, string text, Vector3 localPos, float characterSize)
    {
        var go = new GameObject("Label " + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.font = font;
        mesh.fontSize = 64;
        mesh.characterSize = characterSize;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = Color.white;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    static GameObject Save(GameObject root, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogError($"FactoryBlockoutBuilder: no field '{field}' on {target.GetType().Name}"); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Set(Object target, string field, string value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogError($"FactoryBlockoutBuilder: no field '{field}' on {target.GetType().Name}"); return; }
        p.stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetV2(Object target, string field, Vector2Int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).vector2IntValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetEnum(Object target, string field, int index)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).enumValueIndex = index;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
