using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit validation only; this tool never rewrites the scene.
[InitializeOnLoad]
public static class ARUnifiedSetup
{
    public const string ScenePath = "Assets/Scenes/AR_Conditions.unity";
    private static int frame;
    private static int stage;
    private static GameObject testObstacle;
    private static Vector3 dronePosition;

    static ARUnifiedSetup() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

    [MenuItem("Drone/Validate AR scene (enters Play Mode)")]
    public static void Validate()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            EditorSceneManager.OpenScene(ScenePath);
            var shader = Resources.Load<Shader>("AR/OcclusionAwareRing");
            Require(shader && !ShaderUtil.ShaderHasError(shader), "shader compilation");
            SessionState.SetBool("ARUnified.ValidationRunning", true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception e) { Finish(false, e); }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("ARUnified.ValidationRunning", false)) return;
        frame = stage = 0;
        EditorApplication.update -= ValidateRuntime;
        EditorApplication.update += ValidateRuntime;
    }

    private static void ValidateRuntime()
    {
        if (!EditorApplication.isPlaying || ++frame < 30) return;
        frame = 0;
        try
        {
            var c = UnityEngine.Object.FindObjectOfType<ARConditionController>();
            Require(c && c.enabled, "controller initialized");
            var drone = UnityEngine.Object.FindObjectOfType<DroneController>();
            if (stage == 0)
            {
                Require(c.CurrentCondition == ARCondition.Basic, "default Basic");
                drone.enabled = false;
                drone.GetComponent<Rigidbody>().isKinematic = true;
                drone.transform.position = new Vector3(0.25f, 1f, 1.35f);
                c.tpvCamera.transform.position = new Vector3(0, 2.46f, 0.15f);
            }
            else if (stage <= 4)
            {
                int condition = stage - 1;
                int ar = 1 << LayerMask.NameToLayer("TPV_AR");
                Require((int)c.CurrentCondition == condition, "dropdown condition");
                Require(((c.fpvCamera.cullingMask & ar) != 0) == (condition == 1 || condition == 3), "FPV visibility");
                Require(((c.tpvCamera.cullingMask & ar) != 0) == (condition == 2 || condition == 3), "TPV visibility");
                Require(c.fpvCamera.enabled && c.tpvCamera.enabled && c.dropdown.gameObject.activeInHierarchy, "both views and menu retained");
                var rings = UnityEngine.Object.FindObjectsOfType<LineRenderer>().Where(x => x.name.StartsWith("Ring_")).ToArray();
                Require(rings.Length == 2, "one shared ring pair");
                Require(rings.All(x => x.sharedMaterial.shader.name == "Drone/AR/OcclusionAwareRing" && x.sharedMaterial.passCount == 2), "two-pass shader");
                Require(rings.Any(x => x.sharedMaterial.color == Color.red), "danger warning retained");
                var obstacles = UnityEngine.Object.FindObjectOfType<ObstaclesManager>().obstacles;
                Require(obstacles.Count > 0 && obstacles.All(x => x.GetComponent<MeshFilter>().sharedMesh.vertexCount == 48), "double-sided obstacle mesh");
                string folder = Path.GetFullPath("../ARValidation_v2");
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, ((ARCondition)condition) + ".png"));
                Debug.Log("AR_RUNTIME_PASS: " + (ARCondition)condition);
            }
            else if (stage == 5)
            {
                c.dropdown.Show();
                dronePosition = drone.transform.position;
                testObstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                testObstacle.transform.position = c.fpvCamera.transform.position;
                testObstacle.transform.localScale = Vector3.one * 0.2f;
                Physics.SyncTransforms();
            }
            else if (stage == 6)
            {
                Require(c.dropdown.IsExpanded, "dropdown reopens");
                c.dropdown.Hide();
                var guard = c.fpvCamera.GetComponent<CameraGeometryGuard>();
                Require(guard && guard.WasAdjusted, "camera enclosure resolved");
                var obstacle = testObstacle.GetComponent<Collider>();
                var corners = new Vector3[4];
                c.fpvCamera.CalculateFrustumCorners(new Rect(0, 0, 1, 1), c.fpvCamera.nearClipPlane, Camera.MonoOrStereoscopicEye.Mono, corners);
                foreach (var corner in corners)
                {
                    Vector3 p = c.fpvCamera.transform.TransformPoint(corner);
                    Require((obstacle.ClosestPoint(p) - p).sqrMagnitude > 0.00000001f, "near-plane corners outside solid");
                }
                Require(drone.transform.position == dronePosition, "camera guard does not move drone");
                UnityEngine.Object.Destroy(testObstacle);
                c.enabled = false;
                int ar = 1 << LayerMask.NameToLayer("TPV_AR");
                Require((c.fpvCamera.cullingMask & ar) == 0 && (c.tpvCamera.cullingMask & ar) == 0, "disable hides AR");
                c.enabled = true;
            }
            else
            {
                Require(c.CurrentCondition == ARCondition.BothAR, "re-enable retains condition");
                Debug.Log("AR_VALIDATION_COMPLETE");
                Finish(true, null);
                return;
            }
            if (stage < 4) c.dropdown.value = stage;
            stage++;
        }
        catch (Exception e) { Finish(false, e); }
    }

    private static void Finish(bool success, Exception exception)
    {
        SessionState.SetBool("ARUnified.ValidationRunning", false);
        EditorApplication.update -= ValidateRuntime;
        if (exception != null) Debug.LogException(exception);
        if (Application.isBatchMode) EditorApplication.Exit(success ? 0 : 1);
        else EditorApplication.isPlaying = false;
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new Exception("AR validation failed: " + message);
    }
}
