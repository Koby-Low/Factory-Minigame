using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Builds the factory: materials, prefabs for every machine (the Wonderland ones from the models in
// Assets/Factory/Models/Wonderland: teapot, teacup, top hat; the playing-card atlas from Textures/Playing Cards),
// the toy data, and the FactoryBlockout scene (hall, expansion hall, managers, UI, camera and the player from SampleScene).
// Tools > Toy Factory > Build Blockout (Prefabs + Scene). Running it again rebuilds everything in Assets/Factory
// and the scene, so don't hand-edit those prefabs until the design pass replaces them.
public static class FactoryBlockoutBuilder
{
    const string Root = "Assets/Factory";
    const string MatDir = Root + "/Materials";
    const string PrefabDir = Root + "/Prefabs";
    const string ToyDir = Root + "/Toys";
    const string ModelDir = Root + "/Models/Wonderland";
    const string TexDir = Root + "/Textures";
    const string CardDir = TexDir + "/Playing Cards";
    const string AudioDir = Root + "/Audio";   // the sounds (footsteps cut from the walking clip are in Footsteps)
    const string ScenePath = "Assets/Scenes/FactoryBlockout.unity";
    const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    const string TeddyPrefabPath = "Assets/Prefabs/Teddy-Bear.prefab";

    const float Cell = 2.5f;
    static readonly RectInt HallA = new RectInt(0, 0, 16, 12);
    static readonly RectInt HallB = new RectInt(16, 0, 12, 12);

    static Font font;
    static Material[] grassPatches;   // set at the start of Build, used by the building prefabs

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
        foreach (string dir in new[] { Root, MatDir, PrefabDir, ToyDir, TexDir })
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));

        // ---------- Materials ----------
        // Chessboard floor: one square per grid cell (the texture holds 2 x 2 squares)
        var floor = Mat("Floor", Color.white, smoothness: 0.35f);
        floor.SetTexture("_BaseMap", CheckerTexture());
        floor.SetTextureScale("_BaseMap", new Vector2((HallA.width + HallB.width) / 2f, HallA.height / 2f));
        float hallWidth = (HallA.width + HallB.width) * Cell, hallDepth = HallA.height * Cell;
        var mossLong = MossMaterial("Moss Wall Long", new Vector2((hallWidth + 1.2f) / 4f, 45f / 4f));   // a moss tile every 4 m
        var mossShort = MossMaterial("Moss Wall Short", new Vector2(hallDepth / 4f, 45f / 4f));
        grassPatches = GrassPatchMaterials();
        var metal = Mat("Metal", new Color(0.42f, 0.44f, 0.48f));
        var lamp = Mat("Lamp", Color.white);
        var sorterMat = Mat("Sorter", new Color(0.95f, 0.55f, 0.15f));
        var shredderMat = Mat("Shredder", new Color(0.6f, 0.18f, 0.16f));
        var dark = Mat("Dark", new Color(0.08f, 0.08f, 0.09f));
        var binMat = Mat("Bin", new Color(0.3f, 0.32f, 0.36f));
        var porcelain = Mat("Porcelain", new Color(0.96f, 0.96f, 1f), smoothness: 0.8f);
        var teapotMat = Mat("Teapot", new Color(0.72f, 0.82f, 1f), smoothness: 0.8f);
        var goldTrim = Mat("Gold Trim", new Color(1f, 0.78f, 0.32f), smoothness: 0.75f, metallic: 0.9f);
        var cardFace = CardMaterial("Card Face", CardAtlas(out Rect[] cardFaces));
        var cardBack = CardMaterial("Card Back", CardBackTexture());
        var sparkle = SparkleMaterial();
        var ghostOk = Mat("Ghost Valid", new Color(0.2f, 1f, 0.35f, 0.4f), transparent: true);
        var ghostBad = Mat("Ghost Invalid", new Color(1f, 0.2f, 0.2f, 0.4f), transparent: true);

        // ---------- Toy data ----------
        TeddyDefinition();   // kept for later: the teapot makes top hats now
        ToyDefinition hat = TopHatDefinition();

        // ---------- Prefabs ----------
        var teacup = TeacupPrefab(porcelain);
        var lever = LeverPrefab(metal, dark, lamp);
        var splitter = SplitterPrefab(goldTrim, cardBack.GetTexture("_BaseMap"));
        var merger = MergerPrefab(goldTrim, dark, cardBack.GetTexture("_BaseMap"));
        var scanner = ScannerPrefab(goldTrim);
        var sorter = MachinePrefab<Sorter>("Sorter", "SORT", sorterMat, dark);
        var shipping = ShippingPrefab(goldTrim);
        var shredder = ShredderPrefab(shredderMat, dark);
        var bin = BinPrefab(binMat);
        var chute = TeapotPrefab(teapotMat, goldTrim, bin, hat);
        var boxer = BoxerPrefab(porcelain, goldTrim, teacup);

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
        Cube("Wall South (front)", building, new Vector3(width / 2f, wallH / 2f, -wallT / 2f), new Vector3(width + wallT * 2f, wallH, wallT), mossLong, true);
        Cube("Wall North (back)", building, new Vector3(width / 2f, wallH / 2f, depth + wallT / 2f), new Vector3(width + wallT * 2f, wallH, wallT), mossLong, true);
        Cube("Wall West", building, new Vector3(-wallT / 2f, wallH / 2f, depth / 2f), new Vector3(wallT, wallH, depth), mossShort, true);
        Cube("Wall East", building, new Vector3(width + wallT / 2f, wallH / 2f, depth / 2f), new Vector3(wallT, wallH, depth), mossShort, true);
        var divider = Cube("Wall Between Halls (removed by the expansion)", building, new Vector3(HallA.width * Cell, wallH / 2f, depth / 2f), new Vector3(wallT, wallH, depth), mossShort, true);
        foreach (Renderer r in building.GetComponentsInChildren<Renderer>())
            if (r.name.StartsWith("Wall")) r.shadowCastingMode = ShadowCastingMode.Off;   // tall walls would darken the whole floor

        // Managers
        var factory = new GameObject("Factory");
        var grid = factory.AddComponent<FactoryGrid>();
        SetGrid(grid, divider);
        factory.AddComponent<Economy>();
        var shop = factory.AddComponent<Shop>();
        var conveyors = factory.AddComponent<ConveyorSystem>();
        Set(conveyors, "cardFaceMaterial", cardFace);
        Set(conveyors, "cardBackMaterial", cardBack);
        Set(conveyors, "slotMaterial", dark);
        Set(conveyors, "grassStripMaterial", GrassStripMaterial());
        var faces = new SerializedObject(conveyors);
        var faceList = faces.FindProperty("cardFaces");
        faceList.arraySize = cardFaces.Length;
        for (int i = 0; i < cardFaces.Length; i++) faceList.GetArrayElementAtIndex(i).rectValue = cardFaces[i];
        faces.ApplyModifiedPropertiesWithoutUndo();
        Set(factory.AddComponent<MagicFx>(), "sparkleMaterial", sparkle);
        var audio = factory.AddComponent<FactoryAudio>();
        foreach (var (field, file) in new[] { ("ambient", "ambientSounds"), ("card", "playingcard"), ("doorOpen", "doorOpen"), ("doorClose", "doorClose"),
                                              ("cupBreak", "cupBreak"), ("mirrorGood", "mirrorGood"), ("mirrorBad", "mirrorBad"), ("hatSpawn", "hatSpawn") })
            Set(audio, field, AudioClipAt($"{AudioDir}/{file}.mp3"));
        Set(conveyors, "leverPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Conveyor Lever.prefab").GetComponent<ConveyorLever>());
        var build = factory.AddComponent<BuildController>();
        Set(build, "ghostValid", ghostOk);
        Set(build, "ghostInvalid", ghostBad);

        SetShop(shop, splitter, merger, scanner, sorter, shipping, shredder, boxer, chute);

        // Box pile in the corner (cell 0, 11)
        // (Reload: opening the new scene let go of the earlier reference)
        var pile = BoxPileObject(porcelain, AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Teacup.prefab").GetComponent<Box>(), new Vector2Int(0, 11));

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
        // (no AudioListener on the camera: FactoryAudio puts the listener at the player)
        var factoryCam = camGo.AddComponent<FactoryCamera>();
        Set(build, "cam", cam);

        // Player (copied from SampleScene, switched to the factory controls)
        GameObject player = CopyPlayer(scene);
        if (player != null)
        {
            player.transform.position = new Vector3(7.5f * Cell, 0.05f, 5.5f * Cell);
            player.transform.rotation = Quaternion.identity;
            Set(factoryCam, "target", player.transform);
            Set(audio, "listenerTarget", player.transform);
            // A footstep each time a foot comes down: the steps cut from the walking clip
            var feet = player.GetComponent<FootstepAudio>();
            if (feet == null) feet = player.AddComponent<FootstepAudio>();
            var steps = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir + "/Footsteps" }))
                steps.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
            steps.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var so = new SerializedObject(feet);
            var list = so.FindProperty("steps");
            list.arraySize = steps.Count;
            for (int i = 0; i < steps.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = steps[i];
            so.ApplyModifiedPropertiesWithoutUndo();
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

    // A belt machine made from one of the house models (a box with a hinged door on every side, and the machine's
    // figure on top). The house floats on the cards (its doorways are as wide as the cards and start just under them),
    // so the cups ride through it. The model's +Z faces the front, where the cups leave. Returns the FBX's root.
    static Transform HouseMachine<T>(string name, string file, string housePart, string bodyPart, Material bodyMaterial,
                                     Material gold, Texture cardBack, out GameObject root) where T : ConveyorMachine
    {
        root = new GameObject(name);
        var machine = root.AddComponent<T>();
        Set(machine, "displayName", name);
        var house = root.AddComponent<MachineHouse>();
        var floating = new GameObject("Floating").transform;
        floating.SetParent(root.transform, false);

        Transform model = Model(file, floating, 0f, 3f, SizeBy.Height, centreOn: housePart);
        Transform pivot = model.GetChild(0);
        Renderer box = null;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            if (r.name.Contains(housePart)) box = r;
        float scale = 2.7f / LocalBounds(model, box.gameObject).size.x;   // the house 2.7 m wide: doorways ~1.6 m, the cards' width
        pivot.localScale *= scale;
        pivot.localPosition *= scale;
        model.localPosition = new Vector3(0f, ConveyorSystemBeltHeight - 0.1f, 0f);

        var doorMaterial = Mat("Machine Door", Color.white, smoothness: 0.4f);
        doorMaterial.SetTexture("_BaseMap", cardBack);
        var doors = new List<Transform>();
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (r.name.Contains(bodyPart)) r.sharedMaterial = bodyMaterial;
            else if (r.name.Contains(housePart)) r.sharedMaterial = gold;
            else
            {
                // A door (its pivot is on the hinge): card backs, with flat UVs (the exported ones are squashed)
                var filter = r.GetComponent<MeshFilter>();
                filter.sharedMesh = PlanarUvMesh(filter.sharedMesh, r.transform, $"{ModelDir}/Generated/{file} {r.name}.asset", flip: false, inset: 0.05f);
                r.sharedMaterial = doorMaterial;
                doors.Add(r.transform);
            }
        }
        Set(house, "floatingPart", floating);
        var so = new SerializedObject(house);
        var list = so.FindProperty("doors");
        list.arraySize = doors.Count;
        for (int i = 0; i < doors.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = doors[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        Bounds b = LocalBounds(root.transform, model.gameObject);
        AddBoxCollider(root, new Vector3(0f, b.center.y, 0f), new Vector3(Cell * 0.95f, b.size.y, Cell * 0.95f));
        return pivot.GetChild(0);
    }

    // The Cheshire Cat (pink and purple stripes) standing over the house
    static GameObject SplitterPrefab(Material gold, Texture cardBack)
    {
        var catMaterial = Mat("Cheshire Cat", Color.white, smoothness: 0.25f);
        BodyPoints("Splitter", "Cube.040", "Cube.038", out Vector3[] p, out Vector3[] n, out Vector2[] uv, out int[] tris);
        catMaterial.SetTexture("_BaseMap", PaintOnUvs(TexDir + "/Cheshire Cat.png", p, n, uv, tris, (q, normal) => CheshireColour(q)));
        HouseMachine<Splitter>("Splitter", "Splitter", "Cube.038", "Cube.040", catMaterial, gold, cardBack, out GameObject root);
        return Save(root, "Splitter");
    }

    // A wooden clock standing over the house, its face (+Z in the model) over the front door where the cups leave.
    // Real hands on the face: they start at six o'clock and the minute hand ticks on for every cup.
    static GameObject MergerPrefab(Material gold, Material dark, Texture cardBack)
    {
        BodyPoints("Merger", "Cube.046", "Cube.044", out Vector3[] p, out Vector3[] n, out Vector2[] uv, out int[] tris);
        FindClockFace(p, n, out Vector3 face, out float radius);
        var clockMaterial = Mat("Clock", Color.white, smoothness: 0.45f);
        clockMaterial.SetTexture("_BaseMap", PaintOnUvs(TexDir + "/Clock.png", p, n, uv, tris, (q, normal) => ClockColour(q, normal, face, radius)));
        Transform fbx = HouseMachine<Merger>("Merger", "Merger", "Cube.044", "Cube.046", clockMaterial, gold, cardBack, out GameObject root);

        // The hands, in the model's own units (face is measured from the house's middle)
        Transform houseT = fbx.Find("Cube.044");
        Vector3 houseCentre = fbx.InverseTransformPoint(houseT.TransformPoint(houseT.GetComponent<MeshFilter>().sharedMesh.bounds.center));
        var hands = new GameObject("Hands").transform;
        hands.SetParent(fbx, false);
        hands.localPosition = houseCentre + face + Vector3.forward * radius * 0.04f;
        Transform minute = ClockHand("Minute Hand", hands, radius * 0.82f, radius * 0.07f, radius * 0.02f, dark);
        Transform hour = ClockHand("Hour Hand", hands, radius * 0.52f, radius * 0.1f, radius * 0.04f, dark);
        Cylinder("Hub", hands, new Vector3(0f, 0f, radius * 0.05f), new Vector3(radius * 0.14f, radius * 0.03f, radius * 0.14f), gold)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var merger = root.GetComponent<Merger>();
        Set(merger, "minuteHand", minute);
        Set(merger, "hourHand", hour);
        return Save(root, "Merger");
    }

    // A hypnotising spiral, almost flat (a low dome), floating just above the cards and always turning. The cups hop
    // onto it, spin round once and hop off on the far side (Scanner moves them).
    static GameObject ScannerPrefab(Material gold)
    {
        const float radius = 1.05f, rim = 0.03f, dome = 0.07f;
        var root = new GameObject("Scanner");
        var scanner = root.AddComponent<Scanner>();
        Set(scanner, "displayName", "Scanner");
        var floating = new GameObject("Floating").transform;
        floating.SetParent(root.transform, false);
        floating.localPosition = new Vector3(0f, ConveyorSystemBeltHeight + 0.3f, 0f);

        var spiralGo = new GameObject("Spiral");
        spiralGo.transform.SetParent(floating, false);
        spiralGo.AddComponent<MeshFilter>().sharedMesh = DomeDiscMesh($"{ModelDir}/Generated/Scanner Spiral.asset", radius, rim, dome);
        var material = Mat("Hypno Spiral", Color.white, smoothness: 0.6f);
        Texture2D tex = SpiralTexture(TexDir + "/Hypno Spiral.png", false);
        material.SetTexture("_BaseMap", tex);
        material.SetTexture("_EmissionMap", tex);
        material.SetColor("_EmissionColor", new Color(0.3f, 0.3f, 0.3f));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        spiralGo.AddComponent<MeshRenderer>().sharedMaterial = material;
        // A thin gold ring round the edge
        Cylinder("Rim", floating, new Vector3(0f, rim * 0.5f, 0f), new Vector3(radius * 2f + 0.06f, rim * 0.5f, radius * 2f + 0.06f), gold);

        Set(scanner, "floatingPart", floating);
        Set(scanner, "spiral", spiralGo.transform);
        var so = new SerializedObject(scanner);
        so.FindProperty("spiralTop").floatValue = rim + dome;
        so.ApplyModifiedPropertiesWithoutUndo();
        AddBoxCollider(root, new Vector3(0f, ConveyorSystemBeltHeight + 0.3f, 0f), new Vector3(Cell * 0.9f, 0.6f, Cell * 0.9f));
        return Save(root, "Scanner");
    }

    // A round disc with a low dome on top (rings of vertices), a short edge and a flat underside; UVs seen from above
    static Mesh DomeDiscMesh(string path, float radius, float rim, float dome)
    {
        const int rings = 16, segments = 72;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        System.Func<float, float> heightAt = r => rim + dome * (1f - (r / radius) * (r / radius));
        Vector2 Uv(Vector3 v) => new Vector2(v.x / radius * 0.5f + 0.5f, v.z / radius * 0.5f + 0.5f);

        // Top: centre, then rings
        verts.Add(new Vector3(0f, heightAt(0f), 0f));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int ring = 1; ring <= rings; ring++)
        {
            float r = radius * ring / rings;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var v = new Vector3(Mathf.Cos(a) * r, heightAt(r), Mathf.Sin(a) * r);
                verts.Add(v);
                uvs.Add(Uv(v));
            }
        }
        for (int i = 0; i < segments; i++) tris.AddRange(new[] { 0, 1 + (i + 1) % segments, 1 + i });
        for (int ring = 1; ring < rings; ring++)
        {
            int inner = 1 + (ring - 1) * segments, outer = 1 + ring * segments;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                tris.AddRange(new[] { inner + i, inner + j, outer + i });
                tris.AddRange(new[] { inner + j, outer + j, outer + i });
            }
        }
        // Edge
        int edgeTop = verts.Count;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var v = new Vector3(Mathf.Cos(a) * radius, rim, Mathf.Sin(a) * radius);
            verts.Add(v); uvs.Add(Uv(v));
            verts.Add(new Vector3(v.x, 0f, v.z)); uvs.Add(Uv(v));
        }
        for (int i = 0; i < segments; i++)
        {
            int j = (i + 1) % segments;
            int t0 = edgeTop + i * 2, b0 = t0 + 1, t1 = edgeTop + j * 2, b1 = t1 + 1;
            tris.AddRange(new[] { t0, t1, b0 });
            tris.AddRange(new[] { t1, b1, b0 });
        }
        // Underside
        int under = verts.Count;
        verts.Add(Vector3.zero); uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var v = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            verts.Add(v); uvs.Add(Uv(v));
        }
        for (int i = 0; i < segments; i++) tris.AddRange(new[] { under, under + 1 + i, under + 1 + (i + 1) % segments });

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear();
        mesh.name = Path.GetFileNameWithoutExtension(path);
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // A two-armed spiral. coloured: deep purple and lilac (the scanner); otherwise white arms on clear (the mark under
    // a cup, tinted by the box), fading out at the edge
    static Texture2D SpiralTexture(string path, bool markOnly)
    {
        const int size = 512;
        const float arms = 2f, turns = 3.5f;
        var px = new Color[size * size];
        Color purple = new Color(0.36f, 0.12f, 0.5f), lilac = new Color(0.93f, 0.86f, 1f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float angle = Mathf.Atan2(v, u) / (Mathf.PI * 2f);
                float phase = Mathf.Repeat((angle + r * turns) * arms, 1f);
                // Soft edges: how far inside an arm (the first half of each turn)
                float inArm = Mathf.Min(phase, 0.5f - phase);
                float arm = Mathf.Clamp01(0.5f + (phase < 0.5f ? inArm : -Mathf.Min(phase - 0.5f, 1f - phase)) * 40f);
                if (markOnly)
                {
                    float fade = Mathf.Clamp01((1f - r) / 0.12f) * Mathf.Clamp01(r / 0.08f);
                    px[y * size + x] = new Color(1f, 1f, 1f, arm * fade);
                }
                else px[y * size + x] = Color.Lerp(lilac, purple, arm);
            }
        SaveTexture(path, size, size, px, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // See-through spiral for under a discounted or damaged cup (tinted per box with _BaseColor)
    static Material SpiralMarkMaterial()
    {
        string path = MatDir + "/Spiral Mark.mat";
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_BaseMap", SpiralTexture(TexDir + "/Spiral Mark.png", true));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);   // alpha (additive would vanish on the white cards)
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A hand pointing up from the face's middle (turns about its pivot's Z)
    static Transform ClockHand(string name, Transform parent, float length, float width, float forward, Material m)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = new Vector3(0f, 0f, forward);
        Cube(name + " Blade", pivot, new Vector3(0f, length * 0.42f, 0f), new Vector3(width, length * 1.16f, width * 0.25f), m);
        return pivot;
    }

    // Same as ConveyorSystem's default belt height (the cards float this high)
    const float ConveyorSystemBeltHeight = 1f;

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

    // The looking-glass: a gold-framed mirror that turns to face the cups and swallows them
    static GameObject ShippingPrefab(Material gold)
    {
        var root = new GameObject("Shipping Point");
        var c = root.AddComponent<ShippingPoint>();
        Set(c, "displayName", "Shipping point");
        var turn = new GameObject("Mirror").transform;
        turn.SetParent(root.transform, false);
        turn.localRotation = Quaternion.Euler(0f, 180f, 0f);   // facing back up the belt that brings the cups (it faces the way they travel)
        // Its glass faces +Z; 3 m tall so the glass starts below the cards and the cups go right into it
        Transform model = Model("Mirror", turn, 0f, 3f, SizeBy.Height, centreOn: "Plane.003");
        Renderer glass = null;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (r.name.Contains("Plane.004"))
            {
                glass = r;
                // The exported glass faces backwards and has no UVs: a turned-round copy with flat UVs
                var filter = r.GetComponent<MeshFilter>();
                filter.sharedMesh = PlanarUvMesh(filter.sharedMesh, r.transform, $"{ModelDir}/Generated/Mirror Glass.asset", flip: true, inset: 0f);
                r.sharedMaterial = LookingGlassMaterial();
            }
            else r.sharedMaterial = gold;
        }
        // Two little feet so it stands
        foreach (float x in new[] { -0.75f, 0.75f })
            Cube("Foot", turn, new Vector3(x, 0.06f, 0f), new Vector3(0.16f, 0.12f, 0.9f), gold);
        Set(c, "mirror", turn);
        Set(c, "glass", glass);
        AddBoxCollider(root, new Vector3(0f, 1.5f, 0f), new Vector3(Cell * 0.95f, 3f, Cell * 0.95f));
        AddGrass(root.transform, 6f, Vector3.zero);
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
        AddGrass(root.transform, 6f, Vector3.zero);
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

    // The teapot: toys (top hats) come out of its spout, which points at the bin in front
    static GameObject TeapotPrefab(Material body, Material gold, ChuteBin bin, ToyDefinition toy)
    {
        var root = new GameObject("Teapot");
        var chute = root.AddComponent<FactoryChute>();
        Set(chute, "displayName", "Teapot");
        Set(chute, "binPrefab", bin);
        var so = new SerializedObject(chute);
        var toys = so.FindProperty("toys");
        toys.arraySize = 1;
        toys.GetArrayElementAtIndex(0).objectReferenceValue = toy;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Spout towards +Z (the way it faces), body on the cell, nudged forward so the handle stays off the wall
        Transform model = Model("TeaPot", root.transform, 90f, 3.2f, SizeBy.Height, centreOn: "Circle.003");
        model.localPosition += new Vector3(0f, 0f, 0.25f);
        Renderer spoutRenderer = null;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = r.name.Contains("Circle.004") ? gold : body;   // the lid is gold
            if (r.name.Contains("Curve")) spoutRenderer = r;
        }

        // The spout's tip: its furthest point forward, pointing the way the end of the spout goes
        var spout = new GameObject("Spout").transform;
        spout.SetParent(root.transform, false);
        if (spoutRenderer != null)
        {
            List<Vector3> points = MeshPoints(spoutRenderer, root.transform);
            Vector3 tip = points[0];
            foreach (Vector3 p in points) if (p.z > tip.z) tip = p;
            Vector3 back = Vector3.zero;
            int n = 0;
            foreach (Vector3 p in points)
                if (p.z < tip.z - 0.25f && p.z > tip.z - 0.5f) { back += p; n++; }
            Vector3 dir = n > 0 ? (tip - back / n).normalized : Vector3.forward;
            // Middle of the opening, not its rim: average of the points close to the tip
            Vector3 mouth = Vector3.zero;
            int m = 0;
            foreach (Vector3 p in points) if ((p - tip).sqrMagnitude < 0.04f) { mouth += p; m++; }
            spout.localPosition = m > 0 ? mouth / m : tip;
            spout.localRotation = Quaternion.LookRotation(dir, Vector3.up);
        }
        spout.SetParent(model, true);   // follows the teapot when it lifts and tips to pour
        Set(chute, "spout", spout);
        Set(chute, "pourModel", model);

        AddBoxCollider(root, new Vector3(0f, 1.4f, 0f), new Vector3(Cell * 0.8f, 2.8f, Cell * 0.8f));
        AddGrass(root.transform, 8f, new Vector3(0f, 0f, Cell * 0.5f));   // under the teapot and its bin
        return Save(root, "Toy Chute");
    }

    // A saucer with a teacup waiting on it (the cup is a real teacup box, made by the AutoBoxer)
    static GameObject BoxerPrefab(Material porcelain, Material gold, Box teacup)
    {
        var root = new GameObject("Automatic Boxer");
        var boxer = root.AddComponent<AutoBoxer>();
        Set(boxer, "displayName", "Automatic boxer");
        Set(boxer, "boxPrefab", teacup);
        Cylinder("Saucer", root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.6f, 0.05f, 1.6f), porcelain);
        Cylinder("Saucer Rim", root.transform, new Vector3(0f, 0.03f, 0f), new Vector3(1.75f, 0.03f, 1.75f), gold);
        // Output marker: a little gold diamond (like a card suit) on the side it sends cups to
        Cube("Output", root.transform, new Vector3(0f, 0.09f, 1f), new Vector3(0.3f, 0.04f, 0.3f), gold).transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        AddBoxCollider(root, new Vector3(0f, 0.25f, 0f), new Vector3(Cell * 0.8f, 0.5f, Cell * 0.8f));
        return Save(root, "Automatic Boxer");
    }

    static BoxPile BoxPileObject(Material porcelain, Box boxPrefab, Vector2Int cell)
    {
        var root = new GameObject("Teacup Pile");
        root.transform.position = new Vector3((cell.x + 0.5f) * Cell, 0f, (cell.y + 0.5f) * Cell);
        var pile = root.AddComponent<BoxPile>();
        Set(pile, "boxPrefab", boxPrefab);
        void Cup(Vector3 pos, Vector3 euler)
        {
            Transform cup = Model("TeaCup", root.transform, 0f, 1.2f, SizeBy.Width, centreOnTop: true);
            cup.localPosition += pos;
            cup.localRotation = Quaternion.Euler(euler);
            foreach (Renderer r in cup.GetComponentsInChildren<Renderer>()) r.sharedMaterial = porcelain;
        }
        Cup(new Vector3(-0.5f, 0f, -0.35f), new Vector3(0f, 30f, 0f));
        Cup(new Vector3(0.55f, 0f, 0.3f), new Vector3(0f, -70f, 0f));
        Cup(new Vector3(0f, 0.82f, 0f), new Vector3(8f, 160f, 0f));
        AddBoxCollider(root, new Vector3(0f, 1f, 0f), new Vector3(Cell * 0.9f, 2f, Cell * 0.9f));
        AddGrass(root.transform, 6f, Vector3.zero);
        return pile;
    }

    // ---------- Wonderland: toy, teacup, cards, sparkles ----------

    // The top hat the teapot makes. Its band can go missing on a damaged one.
    static ToyDefinition TopHatDefinition()
    {
        string path = ToyDir + "/Top Hat.asset";
        var def = AssetDatabase.LoadAssetAtPath<ToyDefinition>(path);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<ToyDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }
        def.toyName = "Top Hat";
        def.value = 10f;
        def.weight = 1f;
        def.spawnWeight = 1f;
        def.goldenMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Gold.mat");
        def.reducedTint = new Color(1.5f, 1.15f, 0.75f, 1f);   // faded
        def.parts = new[]
        {
            new ToyDefinition.Part { name = "Hat", bones = "Hat,Hat Cap", canGoMissing = false, screenRect = new Rect(0.22f, 0.08f, 0.56f, 0.55f) },
            new ToyDefinition.Part { name = "Band", bones = "Band", canGoMissing = true, screenRect = new Rect(0.12f, 0.68f, 0.76f, 0.16f) },
        };

        var root = new GameObject("Top Hat");
        root.tag = "Toy";
        Transform model = Model("TopHat", root.transform, 0f, 1f, SizeBy.Widest);
        Renderer hatRenderer = null;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (r.name.Contains("Curve")) r.name = "Band";
            else { r.name = "Hat"; hatRenderer = r; }
        }

        // The crown is open at the top in the model: close it with a disc
        if (hatRenderer != null)
        {
            List<Vector3> points = MeshPoints(hatRenderer, root.transform);
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (Vector3 p in points) { top = Mathf.Max(top, p.y); bottom = Mathf.Min(bottom, p.y); }
            Vector3 centre = Vector3.zero;
            int n = 0;
            foreach (Vector3 p in points) if (p.y > top - (top - bottom) * 0.04f) { centre += p; n++; }
            centre /= Mathf.Max(1, n);
            float radius = 0f;
            foreach (Vector3 p in points) if (p.y > top - (top - bottom) * 0.04f) radius += new Vector2(p.x - centre.x, p.z - centre.z).magnitude;
            radius /= Mathf.Max(1, n);

            var cap = new GameObject("Hat Cap");
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(centre.x, top - 0.01f, centre.z);
            cap.AddComponent<MeshFilter>().sharedMesh = DiscMesh(Root + "/Models/Top Hat Cap.asset", radius * 0.98f);
            cap.AddComponent<MeshRenderer>().sharedMaterial = hatRenderer.sharedMaterial;
        }

        // Physics: a light hat with a brim and a crown
        var body = root.AddComponent<Rigidbody>();
        body.mass = 0.6f;
        body.linearDamping = 0.3f;
        body.angularDamping = 1f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Bounds b = LocalBounds(root.transform, model.gameObject);
        AddBoxCollider(root, new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), new Vector3(b.size.x * 0.95f, 0.1f, b.size.z * 0.95f));
        AddBoxCollider(root, new Vector3(b.center.x, b.center.y, b.center.z), new Vector3(b.size.x * 0.6f, b.size.y, b.size.z * 0.6f));

        var toy = root.AddComponent<Toy>();
        Set(toy, "definition", def);
        def.prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Top Hat.prefab");
        Object.DestroyImmediate(root);
        EditorUtility.SetDirty(def);
        return def;
    }

    // The teacup is the box: the hat stays visible inside it
    static Box TeacupPrefab(Material porcelain)
    {
        var root = new GameObject("Teacup");
        root.tag = "Box";
        Transform visual = Model("TeaCup", root.transform, 0f, 1.2f, SizeBy.Width, centreOnTop: true);
        visual.name = "Visual";
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterial = porcelain;
        Bounds b = LocalBounds(root.transform, visual.gameObject);
        float height = b.size.y, radius = 0.58f;

        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 0.8f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Foot and inside bottom, then a ring of wall pieces (toys fall through the walls into the cup)
        AddBoxCollider(root, new Vector3(0f, height * 0.15f, 0f), new Vector3(0.5f, height * 0.3f, 0.5f));
        AddBoxCollider(root, new Vector3(0f, height * 0.33f, 0f), new Vector3(0.75f, 0.06f, 0.75f));
        var walls = new List<Collider>();
        for (int i = 0; i < 8; i++)
        {
            var w = new GameObject("Wall " + i);
            w.transform.SetParent(root.transform, false);
            w.transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
            var col = w.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, height * 0.65f, radius);
            col.size = new Vector3(radius * 0.85f, height * 0.7f, 0.06f);
            walls.Add(col);
        }
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, height + 0.3f, 0f);
        trigger.size = new Vector3(1.3f, 0.8f, 1.3f);

        var contents = new GameObject("Contents").transform;
        contents.SetParent(root.transform, false);
        contents.localPosition = new Vector3(0f, height * 0.5f, 0f);
        var drop = new GameObject("Drop Point").transform;
        drop.SetParent(root.transform, false);
        drop.localPosition = new Vector3(0f, height + 0.5f, 0f);

        var box = root.AddComponent<Box>();
        var so = new SerializedObject(box);
        so.FindProperty("dropPoint").objectReferenceValue = drop;
        so.FindProperty("contentsAnchor").objectReferenceValue = contents;
        so.FindProperty("markerOffset").vector3Value = new Vector3(0f, 0f, 0.72f);
        so.FindProperty("uprightOnDesk").boolValue = false;
        so.FindProperty("timeBeforeDisappear").floatValue = 0.5f;
        so.FindProperty("spiralMarkMaterial").objectReferenceValue = SpiralMarkMaterial();
        so.FindProperty("spiralMarkSize").floatValue = 1.7f;   // a ring of it shows round the cup's rim
        so.FindProperty("showTags").boolValue = false;          // no coloured tags on the cups: just the spiral
        var wallList = so.FindProperty("wallColliders");
        wallList.arraySize = walls.Count;
        for (int i = 0; i < walls.Count; i++) wallList.GetArrayElementAtIndex(i).objectReferenceValue = walls[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        return Save(root, "Teacup").GetComponent<Box>();
    }

    // All the card pictures in one texture (each card gets a random one); rects says where each is
    static Texture2D CardAtlas(out Rect[] rects)
    {
        string path = TexDir + "/Card Atlas.png";
        string[] files = Directory.GetFiles(CardDir, "*.png");
        System.Array.Sort(files);
        var cards = new Texture2D[files.Length];
        for (int i = 0; i < files.Length; i++)
        {
            var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            full.LoadImage(File.ReadAllBytes(files[i]));
            cards[i] = Resized(full, 250, 363);
            Object.DestroyImmediate(full);
        }
        var atlas = new Texture2D(4096, 4096, TextureFormat.RGBA32, false);
        rects = atlas.PackTextures(cards, 4, 4096, false);
        File.WriteAllBytes(path, atlas.EncodeToPNG());
        foreach (Texture2D c in cards) Object.DestroyImmediate(c);
        Object.DestroyImmediate(atlas);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D Resized(Texture2D source, int width, int height)
    {
        var previous = RenderTexture.active;   // before the Blit, which makes rt the active one
        var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        result.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        return result;
    }

    // Red card back with a white border and a diamond lattice, rounded corners like the card pictures
    static Texture2D CardBackTexture()
    {
        string path = TexDir + "/Card Back.png";
        if (!File.Exists(path))
        {
            const int w = 250, h = 363, corner = 16, border = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            Color red = new Color(0.72f, 0.08f, 0.14f), light = new Color(0.86f, 0.3f, 0.36f), white = new Color(0.97f, 0.96f, 0.93f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Rounded corners
                    float cx = Mathf.Clamp(x, corner, w - 1 - corner), cy = Mathf.Clamp(y, corner, h - 1 - corner);
                    bool inside = new Vector2(x - cx, y - cy).magnitude <= corner;
                    if (!inside) { px[y * w + x] = Color.clear; continue; }
                    bool edge = x < border || y < border || x >= w - border || y >= h - border;
                    bool lattice = Mathf.Abs(((x + y) % 24) - 12) < 1.5f || Mathf.Abs(((x - y + 1000) % 24) - 12) < 1.5f;
                    px[y * w + x] = edge ? white : lattice ? light : red;
                }
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Lit, with the transparent corners cut out
    static Material CardMaterial(string name, Texture2D texture)
    {
        var m = Mat(name, Color.white, smoothness: 0.35f);
        m.SetTexture("_BaseMap", texture);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        m.SetOverrideTag("RenderType", "TransparentCutout");
        EditorUtility.SetDirty(m);
        return m;
    }

    // Additive glowing sparkle for the magic particles (a soft four-pointed star)
    static Material SparkleMaterial()
    {
        string texPath = TexDir + "/Sparkle.png";
        if (!File.Exists(texPath))
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float glow = Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r);
                    float rays = Mathf.Clamp01(1f - Mathf.Abs(u) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(v)) + Mathf.Clamp01(1f - Mathf.Abs(v) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                    float a = Mathf.Clamp01(glow * 0.8f + rays);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        string path = MatDir + "/Sparkle.mat";
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);   // additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------- Models ----------

    enum SizeBy { Height, Widest, Width }

    // Puts one of the Wonderland models under parent: turned yRotation degrees, scaled so its height / widest side /
    // width (x) is size, standing on y = 0 and centred on x/z (on the part named centreOn, or on its top rim)
    static Transform Model(string file, Transform parent, float yRotation, float size, SizeBy sizeBy, string centreOn = null, bool centreOnTop = false)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{file}.fbx");
        var holder = new GameObject(file).transform;
        holder.SetParent(parent, false);
        var pivot = new GameObject("Pivot").transform;
        pivot.SetParent(holder, false);
        var model = (GameObject)Object.Instantiate(source, pivot);
        model.name = file;
        foreach (Animator a in model.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
        pivot.localRotation = Quaternion.Euler(0f, yRotation, 0f);

        Bounds b = LocalBounds(holder, model);
        float measured = sizeBy == SizeBy.Height ? b.size.y : sizeBy == SizeBy.Width ? b.size.x : Mathf.Max(b.size.x, b.size.z);
        pivot.localScale = Vector3.one * (size / measured);
        b = LocalBounds(holder, model);

        Vector3 centre = b.center;
        if (centreOn != null)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                if (r.name.Contains(centreOn)) { centre = LocalBounds(holder, r.gameObject).center; break; }
        }
        else if (centreOnTop)
        {
            var top = new Bounds();
            bool first = true;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                foreach (Vector3 p in MeshPoints(r, holder))
                    if (p.y > b.max.y - b.size.y * 0.05f) { if (first) { top = new Bounds(p, Vector3.zero); first = false; } else top.Encapsulate(p); }
            if (!first) centre = top.center;
        }
        pivot.localPosition = new Vector3(-centre.x, -b.min.y, -centre.z);
        return holder;
    }

    // The mesh's vertices in another transform's space
    static List<Vector3> MeshPoints(Renderer renderer, Transform space)
    {
        var points = new List<Vector3>();
        var filter = renderer.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return points;
        foreach (Vector3 v in filter.sharedMesh.vertices) points.Add(space.InverseTransformPoint(renderer.transform.TransformPoint(v)));
        return points;
    }

    static Bounds LocalBounds(Transform space, GameObject go)
    {
        var b = new Bounds();
        bool first = true;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            foreach (Vector3 p in MeshPoints(r, space))
            {
                if (first) { b = new Bounds(p, Vector3.zero); first = false; }
                else b.Encapsulate(p);
            }
        return b;
    }

    // A copy of a mesh with flat UVs, projected along its thinnest side (v goes up the model), saved as an asset.
    // flip turns it round (for faces exported back to front); inset keeps the UVs off the texture's edges.
    static Mesh PlanarUvMesh(Mesh source, Transform part, string path, bool flip, float inset)
    {
        string dir = Path.GetDirectoryName(path).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), Path.GetFileName(dir));

        Vector3[] verts = source.vertices;
        Bounds b = source.bounds;
        // The mesh axis that points up in the scene, and the widest of the other two
        Vector3 up = part.InverseTransformDirection(Vector3.up);
        int vAxis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
        int uAxis = -1;
        for (int a = 0; a < 3; a++)
            if (a != vAxis && (uAxis < 0 || b.size[a] > b.size[uAxis])) uAxis = a;
        var uvs = new Vector2[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            float u = (verts[i][uAxis] - b.min[uAxis]) / Mathf.Max(1e-6f, b.size[uAxis]);
            float v = (verts[i][vAxis] - b.min[vAxis]) / Mathf.Max(1e-6f, b.size[vAxis]);
            if (up[vAxis] < 0f) v = 1f - v;
            uvs[i] = new Vector2(Mathf.Lerp(inset, 1f - inset, u), Mathf.Lerp(inset, 1f - inset, v));
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear();
        mesh.name = Path.GetFileNameWithoutExtension(path);
        mesh.vertices = verts;
        Vector3[] normals = source.normals;
        int[] tris = source.triangles;
        if (flip)
        {
            for (int i = 0; i < normals.Length; i++) normals[i] = -normals[i];
            for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
        }
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // A model part's vertices (measured from the middle of its house part, in the FBX's own units), normals, UVs and
    // triangles, for painting a texture onto it
    static void BodyPoints(string file, string bodyPart, string housePart, out Vector3[] p, out Vector3[] n, out Vector2[] uv, out int[] tris)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{file}.fbx");
        Transform body = source.transform.Find(bodyPart), houseT = source.transform.Find(housePart);
        Mesh mesh = body.GetComponent<MeshFilter>().sharedMesh;
        Vector3 houseCentre = houseT.TransformPoint(houseT.GetComponent<MeshFilter>().sharedMesh.bounds.center);
        Vector3[] verts = mesh.vertices, norms = mesh.normals;
        p = new Vector3[verts.Length];
        n = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            p[i] = body.TransformPoint(verts[i]) - houseCentre;
            n[i] = body.TransformDirection(norms[i]).normalized;
        }
        uv = mesh.uv;
        tris = mesh.triangles;
    }

    // Paints a texture onto a model's own UVs: every texel gets the colour for its spot (and facing) on the model
    static Texture2D PaintOnUvs(string path, Vector3[] p, Vector3[] n, Vector2[] uv, int[] tris, System.Func<Vector3, Vector3, Color> colourAt)
    {
        const int size = 1024;
        var px = new Color[size * size];
        var filled = new bool[size * size];
        Color first = Color.gray;
        bool any = false;
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            Vector2 ua = uv[a] * size, ub = uv[b] * size, uc = uv[c] * size;
            float area = (ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y);
            if (Mathf.Abs(area) < 1e-8f) continue;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ua.x, Mathf.Min(ub.x, uc.x))) - 1), x1 = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(ua.x, Mathf.Max(ub.x, uc.x))) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ua.y, Mathf.Min(ub.y, uc.y))) - 1), y1 = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(ua.y, Mathf.Max(ub.y, uc.y))) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 s = new Vector2(x + 0.5f, y + 0.5f);
                    float w1 = ((s.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (s.y - ua.y)) / area;
                    float w2 = ((ub.x - ua.x) * (s.y - ua.y) - (s.x - ua.x) * (ub.y - ua.y)) / area;
                    float w0 = 1f - w1 - w2;
                    const float edge = -0.02f;   // a hair over the edge, so islands have no gaps
                    if (w0 < edge || w1 < edge || w2 < edge) continue;
                    int k = y * size + x;
                    if (filled[k] && (w0 < 0f || w1 < 0f || w2 < 0f)) continue;
                    px[k] = colourAt(p[a] * w0 + p[b] * w1 + p[c] * w2, (n[a] * w0 + n[b] * w1 + n[c] * w2).normalized);
                    if (!any) { first = px[k]; any = true; }
                    filled[k] = true;
                }
        }
        // Grow the islands a few texels so mipmaps don't bleed the background in at the seams
        for (int pass = 0; pass < 6; pass++)
        {
            var grown = (bool[])filled.Clone();
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int k = y * size + x;
                    if (filled[k]) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= size || ny >= size || !filled[ny * size + nx]) continue;
                        px[k] = px[ny * size + nx];
                        grown[k] = true;
                        break;
                    }
                }
            filled = grown;
        }
        for (int k = 0; k < px.Length; k++) if (!filled[k]) px[k] = first;
        SaveTexture(path, size, size, px, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // The clock's face: the round flat patch facing forward (+Z). The forward-facing vertices are grouped by how far
    // forward they are; the face is the group that's as tall as it is wide (the largest one, if several are)
    static void FindClockFace(Vector3[] p, Vector3[] n, out Vector3 centre, out float radius)
    {
        var groups = new Dictionary<int, Bounds>();
        for (int i = 0; i < p.Length; i++)
        {
            if (n[i].z < 0.9f) continue;
            int key = Mathf.RoundToInt(p[i].z * 50f);
            if (groups.TryGetValue(key, out Bounds g)) { g.Encapsulate(p[i]); groups[key] = g; }
            else groups[key] = new Bounds(p[i], Vector3.zero);
        }
        Bounds best = new Bounds(Vector3.zero, Vector3.one);
        float bestArea = -1f;
        foreach (Bounds g in groups.Values)
        {
            float w = g.size.x, h = g.size.y;
            if (w < 0.01f || h < 0.01f || Mathf.Min(w, h) / Mathf.Max(w, h) < 0.85f || w * h <= bestArea) continue;
            best = g;
            bestArea = w * h;
        }
        centre = best.center;
        radius = Mathf.Max(best.extents.x, best.extents.y);
    }

    // Dark polished wood with a soft grain, and an ivory face with a gold rim and hour marks
    static Color ClockColour(Vector3 p, Vector3 normal, Vector3 face, float radius)
    {
        Vector2 d = new Vector2(p.x - face.x, p.y - face.y);
        float r = d.magnitude / radius;
        if (normal.z > 0.5f && Mathf.Abs(p.z - face.z) < radius * 0.05f && r < 1.02f)
        {
            if (r > 0.9f) return new Color(0.95f, 0.75f, 0.32f);                     // gold rim
            Color ivory = new Color(0.97f, 0.94f, 0.85f), ink = new Color(0.12f, 0.1f, 0.12f);
            float angle = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;                          // 0 = twelve, clockwise
            float toMark = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 30f) * 30f)) * Mathf.Deg2Rad * r;
            bool quarter = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f)) < 15f;
            if (r > (quarter ? 0.66f : 0.72f) && r < 0.85f && toMark < (quarter ? 0.045f : 0.025f)) return ink;   // hour marks
            float toMinute = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 6f) * 6f)) * Mathf.Deg2Rad * r;
            if (r > 0.81f && r < 0.86f && toMinute < 0.008f) return ink;                 // minute ticks
            if (Mathf.Abs(r - 0.865f) < 0.008f) return ink;                               // ring round the ticks
            return Color.Lerp(ivory, new Color(0.9f, 0.85f, 0.74f), Mathf.SmoothStep(0.5f, 0.9f, r) * 0.6f);
        }
        Color light = new Color(0.5f, 0.27f, 0.15f), darkWood = new Color(0.28f, 0.13f, 0.07f);
        float grain = Mathf.Sin((p.x * 0.7f + p.z * 0.9f) * 22f + Fbm(p.y * 1.3f + 4f, p.x * 0.8f + p.z * 0.8f) * 9f) * 0.5f + 0.5f;
        return Color.Lerp(darkWood, light, grain * 0.55f + Fbm(p.x * 3f, p.y * 3f + p.z * 3f) * 0.35f);
    }

    static Color CheshireColour(Vector3 p)
    {
        Color pink = new Color(0.93f, 0.48f, 0.74f), purple = new Color(0.47f, 0.2f, 0.6f);
        // Wavy stripes going round the body (they curl into rings on top of the head)
        float wave = 0.12f * Mathf.Sin(p.x * 2.1f + p.z * 1.3f) + 0.05f * Mathf.Sin(p.z * 4f - p.x * 1.7f);
        float band = Mathf.Repeat((p.y + wave) / 0.42f, 1f);
        const float purplePart = 0.42f;
        float signedDistance = band < purplePart ? Mathf.Min(band, purplePart - band) : -Mathf.Min(band - purplePart, 1f - band);
        return Color.Lerp(pink, purple, Mathf.Clamp01(0.5f + signedDistance / 0.04f));
    }

    // The looking-glass: silvery and a little misty, with a soft glow of its own
    static Material LookingGlassMaterial()
    {
        string texPath = TexDir + "/Looking Glass.png";
        const int w = 256, h = 512;
        var px = new Color[w * h];
        Color silver = new Color(0.78f, 0.84f, 0.95f), lavender = new Color(0.56f, 0.5f, 0.84f), pale = new Color(0.95f, 0.96f, 1f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float mist = Fbm(u * 2.5f + 7.3f, v * 4f + Fbm(u * 3f, v * 3f) * 1.5f);
                Color c = Color.Lerp(lavender, silver, Mathf.SmoothStep(0.25f, 0.75f, mist));
                float streak = Mathf.Exp(-Mathf.Pow((u - v * 0.6f - 0.05f) / 0.07f, 2f)) * 0.5f + Mathf.Exp(-Mathf.Pow((u - v * 0.6f + 0.2f) / 0.03f, 2f)) * 0.3f;
                c = Color.Lerp(c, pale, Mathf.Clamp01(streak + v * 0.15f));
                c.a = 1f;
                px[y * w + x] = c;
            }
        SaveTexture(texPath, w, h, px, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        var m = Mat("Looking Glass", Color.white, smoothness: 0.95f, metallic: 0.5f);
        m.SetTexture("_BaseMap", tex);
        m.SetTexture("_EmissionMap", tex);
        m.SetColor("_EmissionColor", new Color(0.45f, 0.45f, 0.55f));
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A flat round disc facing up (and down), saved as an asset so prefabs can use it
    static Mesh DiscMesh(string path, float radius)
    {
        const int segments = 32;
        var verts = new List<Vector3> { Vector3.zero };
        var normals = new List<Vector3> { Vector3.up };
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            normals.Add(Vector3.up);
        }
        int down = verts.Count;
        for (int i = 0; i < down; i++) { verts.Add(verts[i] - Vector3.up * 0.002f); normals.Add(Vector3.down); }
        var tris = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % segments;
            tris.AddRange(new[] { 0, b, a });
            tris.AddRange(new[] { down, down + a, down + b });
        }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear();
        mesh.name = "Top Hat Cap";
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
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
            ("boxer", "Automatic boxer", "Goes on a teapot's bin. A teacup waits under the spout, catches the hat and flies onto the belt it faces.", PlaceKind.AtChute, 400f, 0f, boxer, 1, 0),
            ("merger", "Merger", "Goes on a straight belt. Takes boxes in from the back, left and right and sends them out of the front.", PlaceKind.OnConveyor, 60f, 0f, merger, 1, 0),
            ("shipping", "Shipping point", "The looking-glass: teacups a belt brings here go through it and are sold.", PlaceKind.Building, 150f, 0f, shipping, 2, 0),
            ("splitter", "Splitter", "The Cheshire Cat's house. Goes on a straight belt and sends teacups out of the front, left and right in turns.", PlaceKind.OnConveyor, 60f, 0f, splitter, 2, 0),
            ("scanner", "Scanner", "Goes on a straight belt. Each teacup spins on it for 1.5 s while it's stamped with its toy's quality, however fast the belt is: busy lines need a splitter and more scanners. Doesn't sort.", PlaceKind.OnConveyor, 300f, 0f, scanner, 3, 0),
            ("sorter", "Sorter", "Goes on a straight belt. Sends boxes to its exits by their stamp; click it to choose per exit.", PlaceKind.OnConveyor, 500f, 0f, sorter, 4, 0),
            ("shredder", "Shredder", "Destroys what it gets: no money, no effect on satisfaction. Works by itself when a belt feeds it.", PlaceKind.Building, 600f, 0f, shredder, 5, 0),
            ("expansion", "Factory expansion", "Opens up the second hall.", PlaceKind.Expansion, 3000f, 0f, null, 6, 1),
            ("chute2", "Second teapot", "A second teapot that pours out top hats, with its own bin. Put an automatic boxer on it to box them.", PlaceKind.Building, 2500f, 0f, chute, 7, 1),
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

    // A sound from Assets/Factory/Audio (long ones stream instead of sitting in memory)
    static AudioClip AudioClipAt(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) { Debug.LogWarning($"FactoryBlockoutBuilder: no sound at {path}"); return null; }
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip != null && clip.length > 6f)
        {
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.Streaming)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
        }
        return clip;
    }

    static Material Mat(string name, Color colour, bool transparent = false, float smoothness = 0.2f, float metallic = 0f)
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
        else
        {
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // 2 x 2 chessboard squares, tiled so each square is one grid cell
    static Texture2D CheckerTexture()
    {
        string path = TexDir + "/Checker.png";
        if (!File.Exists(path))
        {
            const int size = 256, half = size / 2;
            Color light = new Color(0.93f, 0.91f, 0.86f), dark = new Color(0.12f, 0.12f, 0.14f);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = (x < half) == (y < half) ? light : dark;
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // The moss texture pack (colour, normal, ambient occlusion), tiled for a wall of that size
    static Material MossMaterial(string name, Vector2 tiling)
    {
        const string dir = TexDir + "/Moss/Moss004_2K-JPG_";
        var m = Mat(name, Color.white, smoothness: 0.1f);
        m.SetTexture("_BaseMap", ImportedTexture(dir + "Color.jpg", false));
        m.SetTexture("_BumpMap", ImportedTexture(dir + "NormalGL.jpg", true));
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_OcclusionMap", ImportedTexture(dir + "AmbientOcclusion.jpg", false));
        m.SetFloat("_OcclusionStrength", 1f);
        m.EnableKeyword("_OCCLUSIONMAP");
        m.SetTextureScale("_BaseMap", tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D ImportedTexture(string path, bool normalMap)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        bool changed = false;
        if (normalMap && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
        if (!normalMap && path.Contains("AmbientOcclusion") && importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
        if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Grass that looks painted onto the floor: the grass texture (2 x 2 tiles) with a soft noisy blob as its alpha
    // that fades out at the edge with a dry-brush speckle. A few different blobs, so the patches under buildings
    // don't all look the same. Regenerated on every build.
    static Material[] GrassPatchMaterials()
    {
        const int variants = 3, size = 1024;
        Color[] grassPx = GrassPixels(size / 2);

        var result = new Material[variants];
        for (int v = 0; v < variants; v++)
        {
            string path = $"{TexDir}/Grass Patch {v + 1}.png";
            var rng = new System.Random(1234 + v * 77);
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * 2f - 1f, w = y / (float)size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + w * w);
                    float n = Fbm(ox + x / (float)size * 3f, oy + y / (float)size * 3f);
                    float fine = Mathf.PerlinNoise(ox * 3f + x / (float)size * 40f, oy * 3f + y / (float)size * 40f);
                    float value = (1f - r) * 3.2f + (n - 0.5f) * 0.9f;   // solid most of the way out; noise pushes the edge in and out
                    Color c = grassPx[(y % (size / 2)) * (size / 2) + (x % (size / 2))] * Mathf.Lerp(0.85f, 1.1f, n);
                    c.a = PaintAlpha(value, fine);
                    px[y * size + x] = c;
                }
            SaveTexture(path, size, size, px, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            result[v] = PaintMaterial($"Grass Patch {v + 1}", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        return result;
    }

    // A strip of painted grass for under the cards of a conveyor line: fades out at both sides, repeats along its
    // length (u = across, v = along, one repeat every 5 m)
    static Material GrassStripMaterial()
    {
        const int width = 512, length = 1024;
        string path = TexDir + "/Grass Strip.png";
        Color[] grassPx = GrassPixels(512);
        var px = new Color[width * length];
        for (int y = 0; y < length; y++)
            for (int x = 0; x < width; x++)
            {
                float a = Mathf.Abs(x / (float)(width - 1) * 2f - 1f);   // 0 in the middle, 1 at the sides
                float fy = y / (float)length;
                // Noise that repeats along the strip: blend the noise with itself one length further on
                float n = Mathf.Lerp(Fbm(x / 160f, fy * 6f), Fbm(x / 160f, fy * 6f - 6f), fy);
                float fine = Mathf.Lerp(Mathf.PerlinNoise(x / 14f, fy * 70f), Mathf.PerlinNoise(x / 14f, fy * 70f - 70f), fy);
                float value = (1f - a) * 4f + (n - 0.5f) * 0.8f;   // solid under and just beside the cards, fading at the sides
                Color c = grassPx[(y % 512) * 512 + x] * Mathf.Lerp(0.85f, 1.1f, n);
                c.a = PaintAlpha(value, fine);
                px[y * width + x] = c;
            }
        SaveTexture(path, width, length, px, TextureWrapMode.Clamp, TextureWrapMode.Repeat);
        return PaintMaterial("Grass Strip", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
    }

    // Solid in the middle, fading out towards the edge, with a speckled dry-brush look where it's thin
    static float PaintAlpha(float value, float fine)
    {
        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, value));
        float speckle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, fine));
        a *= Mathf.Lerp(0.35f + 0.65f * speckle, 1f, a);
        return a;
    }

    static float Fbm(float x, float y)
    {
        float n = 0f, amp = 0.5f, freq = 1f;
        for (int o = 0; o < 4; o++) { n += amp * Mathf.PerlinNoise(x * freq, y * freq); amp *= 0.5f; freq *= 2.1f; }
        return n / 0.9375f;
    }

    // The grass colour texture, resized to size x size
    static Color[] GrassPixels(int size)
    {
        var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        full.LoadImage(File.ReadAllBytes(TexDir + "/Grass/Grass001_2K-JPG_Color.jpg"));
        Texture2D small = Resized(full, size, size);
        Color[] px = small.GetPixels();
        Object.DestroyImmediate(full);
        Object.DestroyImmediate(small);
        return px;
    }

    static void SaveTexture(string path, int width, int height, Color[] px, TextureWrapMode wrapU, TextureWrapMode wrapV)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapModeU = wrapU;
        importer.wrapModeV = wrapV;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
    }

    // Lit and see-through (alpha blended), so the soft edges blend into the floor
    static Material PaintMaterial(string name, Texture2D texture)
    {
        var m = Mat(name, Color.white, smoothness: 0.05f);
        m.SetTexture("_BaseMap", texture);
        m.SetFloat("_AlphaClip", 0f);
        m.DisableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        // Plain alpha blending: "preserve specular" would keep shining where the grass is see-through and lighten the
        // floor in a square around every patch
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetFloat("_Smoothness", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A grass patch lying on the floor under a building (picks its own shape, turn and size when the game runs)
    static void AddGrass(Transform root, float size, Vector3 offset)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Grass Patch";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root, false);
        quad.transform.localPosition = offset + Vector3.up * 0.012f;
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(size, size, 1f);
        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = grassPatches[0];
        r.shadowCastingMode = ShadowCastingMode.Off;
        var patch = quad.AddComponent<GrassPatch>();
        var so = new SerializedObject(patch);
        var list = so.FindProperty("variants");
        list.arraySize = grassPatches.Length;
        for (int i = 0; i < grassPatches.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = grassPatches[i];
        so.ApplyModifiedPropertiesWithoutUndo();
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
