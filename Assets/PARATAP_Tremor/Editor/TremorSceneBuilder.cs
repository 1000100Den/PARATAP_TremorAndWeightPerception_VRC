using UnityEditor;
using UnityEngine;

// PARATAP_TremorAndWeightPerception_VRC v0.1.0
// Builds the primitive proxy hand (right) and the experiment booth.
// Plain editor code only: no Udon wiring is done here. Attach
// ProxyHandTremorController by hand following docs/setup-procedure.md.
public static class TremorSceneBuilder
{
    private const string Root = "Assets/PARATAP_Tremor";
    private const string MatDir = Root + "/Materials";

    // Finger layout: name, knuckle X, segment lengths (proximal, middle, distal)
    private static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky" };
    private static readonly float[] KnuckleX = { -0.030f, -0.010f, 0.010f, 0.029f };
    private static readonly float[,] SegLen =
    {
        { 0.042f, 0.028f, 0.024f },
        { 0.048f, 0.032f, 0.026f },
        { 0.044f, 0.030f, 0.024f },
        { 0.034f, 0.022f, 0.020f },
    };
    private static readonly float[] SegRadius = { 0.0085f, 0.0075f, 0.0065f };

    [MenuItem("PARATAP/Build Proxy Hand (Right)")]
    public static void BuildHand()
    {
        if (!ConfirmRebuild("ProxyHand_R")) return;

        Material skin = GetMaterial("HandSkin", new Color(0.96f, 0.76f, 0.62f));

        GameObject hand = new GameObject("ProxyHand_R");
        Undo.RegisterCreatedObjectUndo(hand, "Build Proxy Hand");

        // Palm: origin is the wrist, fingers extend along +Z, dorsal side is +Y.
        GameObject palm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        palm.name = "Palm";
        palm.transform.SetParent(hand.transform, false);
        palm.transform.localPosition = new Vector3(0f, 0f, 0.045f);
        palm.transform.localScale = new Vector3(0.082f, 0.025f, 0.09f);
        SetMaterial(palm, skin);

        int jointIndex = 0;
        string jointList = "Finger joints in controller order (fingerJoints / fingerMaxCurl):\n";

        for (int f = 0; f < 4; f++)
        {
            Transform parent = hand.transform;
            Vector3 jointPos = new Vector3(KnuckleX[f], 0f, 0.088f);
            for (int s = 0; s < 3; s++)
            {
                GameObject joint = new GameObject("J" + jointIndex.ToString("00") + "_" + FingerNames[f] + "_" + s);
                joint.transform.SetParent(parent, false);
                joint.transform.localPosition = jointPos;
                AddSegmentMesh(joint, SegLen[f, s], SegRadius[s], skin);
                jointList += jointIndex + ": " + joint.name + "  maxCurl=" + MaxCurl(s, false) + "\n";
                jointIndex++;
                parent = joint.transform;
                jointPos = new Vector3(0f, 0f, SegLen[f, s]);
            }
        }

        // Thumb: base on the -X side (right hand, palm down, fingers forward),
        // yawed outward. Curl still uses each joint's local +X (controller multiplies
        // the base rotation), which approximates thumb flexion.
        {
            Transform parent = hand.transform;
            Vector3 jointPos = new Vector3(-0.042f, -0.006f, 0.028f);
            float[] thumbLen = { 0.034f, 0.028f, 0.024f };
            for (int s = 0; s < 3; s++)
            {
                GameObject joint = new GameObject("J" + jointIndex.ToString("00") + "_Thumb_" + s);
                joint.transform.SetParent(parent, false);
                joint.transform.localPosition = jointPos;
                if (s == 0) joint.transform.localRotation = Quaternion.Euler(0f, -52f, -12f);
                AddSegmentMesh(joint, thumbLen[s], SegRadius[s], skin);
                jointList += jointIndex + ": " + joint.name + "  maxCurl=" + MaxCurl(s, true) + "\n";
                jointIndex++;
                parent = joint.transform;
                jointPos = new Vector3(0f, 0f, thumbLen[s]);
            }
        }

        Selection.activeGameObject = hand;
        Debug.Log("[PARATAP_Tremor] ProxyHand_R built.\n" + jointList);
    }

    [MenuItem("PARATAP/Build Booth")]
    public static void BuildBooth()
    {
        if (!ConfirmRebuild("TremorBooth")) return;

        Material tableMat = GetMaterial("Table", new Color(0.35f, 0.35f, 0.38f));
        Material refMat = GetMaterial("BoxReference", new Color(0.25f, 0.45f, 0.85f));
        Material compMat = GetMaterial("BoxComparison", new Color(0.85f, 0.45f, 0.25f));
        Material barMat = GetMaterial("TargetBar", Color.yellow);

        GameObject booth = new GameObject("TremorBooth");
        Undo.RegisterCreatedObjectUndo(booth, "Build Booth");

        // Table top: upper surface at y = 0.75 (paper used a 75 cm desk, seated).
        GameObject table = GameObject.CreatePrimitive(PrimitiveType.Cube);
        table.name = "Table";
        table.transform.SetParent(booth.transform, false);
        table.transform.localPosition = new Vector3(0f, 0.73f, 0f);
        table.transform.localScale = new Vector3(0.95f, 0.04f, 0.55f);
        SetMaterial(table, tableMat);

        BuildBox(booth.transform, "Box_Reference", new Vector3(-0.20f, 0.85f, 0.02f), refMat, barMat);
        BuildBox(booth.transform, "Box_Comparison", new Vector3(0.20f, 0.85f, 0.02f), compMat, barMat);

        // Panel board: put a Canvas + Buttons on this in the setup procedure.
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "PanelBoard";
        panel.transform.SetParent(booth.transform, false);
        panel.transform.localPosition = new Vector3(0f, 1.18f, 0.30f);
        panel.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
        panel.transform.localScale = new Vector3(0.62f, 0.40f, 0.02f);
        SetMaterial(panel, tableMat);

        Selection.activeGameObject = booth;
        Debug.Log("[PARATAP_Tremor] TremorBooth built. Boxes: 0=Box_Reference, 1=Box_Comparison.");
    }

    private static void BuildBox(Transform parent, string name, Vector3 center, Material boxMat, Material barMat)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = center;
        box.transform.localScale = new Vector3(0.20f, 0.20f, 0.20f);
        SetMaterial(box, boxMat);

        GameObject grab = new GameObject(name + "_GrabPoint");
        grab.transform.SetParent(parent, false);
        grab.transform.localPosition = center + new Vector3(0f, 0.14f, 0f);

        // Target bar: the box centre reaching home + 0.20 m counts as reached.
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name + "_TargetBar";
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = center + new Vector3(0f, 0.20f, 0f);
        bar.transform.localScale = new Vector3(0.24f, 0.012f, 0.24f);
        SetMaterial(bar, barMat);
        Object.DestroyImmediate(bar.GetComponent<Collider>());
    }

    private static float MaxCurl(int segment, bool thumb)
    {
        if (thumb) return segment == 0 ? 45f : (segment == 1 ? 55f : 40f);
        return segment == 0 ? 70f : (segment == 1 ? 95f : 65f);
    }

    private static void AddSegmentMesh(GameObject joint, float len, float radius, Material mat)
    {
        GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        mesh.name = "Seg";
        mesh.transform.SetParent(joint.transform, false);
        // Capsule axis is +Y; rotate so it lies along +Z and centre it on the segment.
        mesh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        mesh.transform.localPosition = new Vector3(0f, 0f, len * 0.5f);
        mesh.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        SetMaterial(mesh, mat);
        Object.DestroyImmediate(mesh.GetComponent<Collider>());
    }

    private static void SetMaterial(GameObject go, Material mat)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
    }

    private static Material GetMaterial(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials"))
        {
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "PARATAP_Tremor");
            AssetDatabase.CreateFolder(Root, "Materials");
        }
        string path = MatDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard")) { color = color };
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    private static bool ConfirmRebuild(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        if (existing == null) return true;
        bool ok = EditorUtility.DisplayDialog("PARATAP",
            objectName + " already exists. Delete and rebuild?", "Rebuild", "Cancel");
        if (ok) Object.DestroyImmediate(existing);
        return ok;
    }
}
