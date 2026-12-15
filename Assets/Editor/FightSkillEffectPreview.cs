using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds a "Play Preview" bar to the Inspector header of combat skill effect prefabs.
/// Only prefabs under <see cref="AllowedFolders"/> get the bar; every other prefab is skipped.
/// The preview instance is a temporary, unsaved object in the open scene, simulated in Edit Mode.
/// </summary>
[InitializeOnLoad]
public static class FightSkillEffectPreview
{
    // Only combat skill effects. Add or remove folders here.
    private static readonly string[] AllowedFolders =
    {
        "Assets/Prefabs/EcEntity/Fight/FightSkill/",
        "Assets/Effect/prefabs/Fighting/",
    };

    private const string PreviewPrefix = "[SkillPreview] ";
    private const float LoopGap = 0.5f;

    private static GameObject previewInstance;
    private static GameObject previewSource;
    private static GameObject hiddenStageRoot;
    private static ParticleSystem[] rootSystems = new ParticleSystem[0];
    private static PlayableDirector[] directors = new PlayableDirector[0];
    private static Animator[] animators = new Animator[0];

    private static bool isPlaying;
    private static bool loop = EditorPrefs.GetBool("FightSkillEffectPreview.Loop", true);
    private static float speed = EditorPrefs.GetFloat("FightSkillEffectPreview.Speed", 1f);
    private static bool activateInactive = EditorPrefs.GetBool("FightSkillEffectPreview.ActivateInactive", true);
    private static float currentTime;
    private static float duration;
    private static double lastUpdateTime;

    static FightSkillEffectPreview()
    {
        Editor.finishedDefaultHeaderGUI += OnHeaderGUI;
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged += _ => DestroyPreview();
        AssemblyReloadEvents.beforeAssemblyReload += DestroyPreview;
        EditorSceneManager.sceneClosing += (_, __) => DestroyPreview();
        EditorSceneManager.sceneSaving += (_, __) => DestroyPreview();
        PrefabStage.prefabStageClosing += _ => DestroyPreview();
        PrefabStage.prefabStageOpened += _ => DestroyPreview();
    }

    // Resolves the prefab asset behind the inspected object: a prefab asset in the Project window,
    // any object inside an open Prefab Mode stage, or a prefab instance in a scene.
    private static bool IsFightSkillPrefab(Object target, out GameObject prefab)
    {
        prefab = null;
        GameObject go = target as GameObject;
        if (go == null) return false;

        string path = AssetDatabase.GetAssetPath(go);
        if (string.IsNullOrEmpty(path))
        {
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(go);
            if (stage != null) path = stage.assetPath;
        }
        if (string.IsNullOrEmpty(path) && PrefabUtility.IsPartOfPrefabInstance(go))
        {
            path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
        }
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab")) return false;

        path = path.Replace('\\', '/');
        if (!AllowedFolders.Any(f => path.StartsWith(f))) return false;

        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return prefab != null;
    }

    private static void OnHeaderGUI(Editor editor)
    {
        if (editor.targets.Length != 1 || !IsFightSkillPrefab(editor.target, out GameObject prefab)) return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Fight Skill Effect Preview", EditorStyles.boldLabel);

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Preview chỉ dùng trong Edit Mode.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        bool previewingThis = previewInstance != null && previewSource == prefab;

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.55f, 0.9f, 0.55f);
        if (GUILayout.Button(previewingThis && isPlaying ? "■ Restart" : "▶ Play Preview", GUILayout.Height(26)))
        {
            StartPreview(prefab);
        }
        GUI.backgroundColor = Color.white;

        using (new EditorGUI.DisabledScope(!previewingThis))
        {
            if (GUILayout.Button(isPlaying ? "Pause" : "Resume", GUILayout.Height(26), GUILayout.Width(70)))
            {
                isPlaying = !isPlaying;
                lastUpdateTime = EditorApplication.timeSinceStartup;
            }
            if (GUILayout.Button("Stop", GUILayout.Height(26), GUILayout.Width(60)))
            {
                DestroyPreview();
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUI.BeginChangeCheck();
        loop = EditorGUILayout.Toggle("Loop", loop);
        speed = EditorGUILayout.Slider("Speed", speed, 0.1f, 2f);
        activateInactive = EditorGUILayout.Toggle(
            new GUIContent("Bật object đang tắt", "Bật các object effect đang tắt sẵn trong prefab (chỉ trên bản preview). Áp dụng khi bấm Play."),
            activateInactive);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetBool("FightSkillEffectPreview.ActivateInactive", activateInactive);
            EditorPrefs.SetBool("FightSkillEffectPreview.Loop", loop);
            EditorPrefs.SetFloat("FightSkillEffectPreview.Speed", speed);
        }

        if (previewingThis)
        {
            EditorGUILayout.LabelField("Time", $"{currentTime:0.00}s / {duration:0.00}s");
            if (GUILayout.Button("Frame in Scene View"))
            {
                FrameSceneView();
            }
            editor.Repaint();
        }
        else if (previewInstance != null && previewSource != null)
        {
            EditorGUILayout.LabelField("Đang preview", previewSource.name);
        }

        EditorGUILayout.EndVertical();
    }

    private static void StartPreview(GameObject prefab)
    {
        DestroyPreview();

        previewSource = prefab;
        previewInstance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        previewInstance.name = PreviewPrefix + prefab.name;

        // In Prefab Mode, play a copy inside the stage and hide the edited contents (view only,
        // nothing is written to the prefab), so Timeline/Animator never touch the saved prefab.
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null)
        {
            SceneManager.MoveGameObjectToScene(previewInstance, stage.scene);
            hiddenStageRoot = stage.prefabContentsRoot;
            SceneVisibilityManager.instance.Hide(hiddenStageRoot, true);
        }
        // Not saved with the scene and kept out of Undo.
        foreach (Transform t in previewInstance.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.hideFlags = HideFlags.DontSave;
        }

        if (activateInactive) ActivateEffectObjects(previewInstance);

        ParticleSystem[] all = previewInstance.GetComponentsInChildren<ParticleSystem>(true)
                                              .Where(ps => ps.gameObject.activeInHierarchy).ToArray();
        // Simulate only top-level systems with children; sub-emitters are driven by their parents.
        rootSystems = all.Where(ps => ps.transform.parent == null
                                      || ps.transform.parent.GetComponentInParent<ParticleSystem>(true) == null)
                         .ToArray();
        directors = previewInstance.GetComponentsInChildren<PlayableDirector>(true);
        animators = previewInstance.GetComponentsInChildren<Animator>(true)
                                   .Where(a => a.runtimeAnimatorController != null).ToArray();

        duration = ComputeDuration(all);
        currentTime = 0f;
        isPlaying = true;
        lastUpdateTime = EditorApplication.timeSinceStartup;

        ResetSimulation();
        SceneView.RepaintAll();
    }

    // Skill prefabs ship with effect children disabled (the game enables them from code at runtime).
    // On the preview copy only, turn on every object that holds a ParticleSystem, plus its parents.
    private static void ActivateEffectObjects(GameObject root)
    {
        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            for (Transform t = ps.transform; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                if (t == root.transform) break;
            }
        }
    }

    private static float ComputeDuration(IEnumerable<ParticleSystem> systems)
    {
        float d = 0f;
        foreach (ParticleSystem ps in systems)
        {
            ParticleSystem.MainModule main = ps.main;
            float end = main.startDelay.constantMax + main.duration + main.startLifetime.constantMax;
            if (end > d) d = end;
        }
        foreach (PlayableDirector dir in directors)
        {
            if (dir.playableAsset != null && (float)dir.duration > d) d = (float)dir.duration;
        }
        // Some effects are configured with looping systems; cap so the loop still restarts.
        return Mathf.Clamp(d, 0.5f, 10f);
    }

    private static void ResetSimulation()
    {
        foreach (ParticleSystem ps in rootSystems)
        {
            if (ps == null) continue;
            ps.Simulate(0f, true, true);
        }
        foreach (PlayableDirector dir in directors)
        {
            if (dir == null) continue;
            dir.time = 0;
            dir.Evaluate();
        }
        foreach (Animator anim in animators)
        {
            if (anim == null) continue;
            anim.Rebind();
            anim.Update(0f);
        }
    }

    private static void OnEditorUpdate()
    {
        if (previewInstance == null)
        {
            if (previewSource != null) ClearState();
            return;
        }
        if (!isPlaying) return;

        double now = EditorApplication.timeSinceStartup;
        float dt = Mathf.Min((float)(now - lastUpdateTime), 0.1f) * speed;
        lastUpdateTime = now;

        currentTime += dt;
        if (currentTime > duration + LoopGap)
        {
            if (loop)
            {
                currentTime = 0f;
                ResetSimulation();
            }
            else
            {
                isPlaying = false;
            }
            SceneView.RepaintAll();
            return;
        }

        foreach (ParticleSystem ps in rootSystems)
        {
            if (ps != null) ps.Simulate(dt, true, false);
        }
        foreach (PlayableDirector dir in directors)
        {
            if (dir == null) continue;
            dir.time = Mathf.Min(currentTime, (float)dir.duration);
            dir.Evaluate();
        }
        foreach (Animator anim in animators)
        {
            if (anim != null) anim.Update(dt);
        }

        SceneView.RepaintAll();
    }

    private static void FrameSceneView()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null || previewInstance == null) return;

        Renderer[] renderers = previewInstance.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(previewInstance.transform.position, Vector3.one * 2f);
        foreach (Renderer r in renderers)
        {
            if (r.bounds.size.sqrMagnitude > 0f && r.bounds.size.sqrMagnitude < 10000f) bounds.Encapsulate(r.bounds);
        }
        view.Frame(bounds, false);
    }

    [MenuItem("Tools/Fight Skill Preview/Stop Preview")]
    private static void DestroyPreview()
    {
        if (previewInstance != null) Object.DestroyImmediate(previewInstance);
        if (hiddenStageRoot != null) SceneVisibilityManager.instance.Show(hiddenStageRoot, true);
        hiddenStageRoot = null;
        ClearState();
        SceneView.RepaintAll();
    }

    private static void ClearState()
    {
        previewInstance = null;
        previewSource = null;
        rootSystems = new ParticleSystem[0];
        directors = new PlayableDirector[0];
        animators = new Animator[0];
        isPlaying = false;
        currentTime = 0f;
    }
}
