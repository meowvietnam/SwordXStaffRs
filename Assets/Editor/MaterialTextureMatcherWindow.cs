using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class MaterialTextureMatcherWindow : EditorWindow
{
    private DefaultAsset targetMaterialFolderAsset;
    private DefaultAsset sourceMaterialFolderAsset;
    private string targetMaterialFolderPath = "Assets/AppearanceAssets/Character/Model/Female_1";
    private string sourceMaterialFolderPath = "Assets/AppearanceAssets/Character/Model/Female_1/Materials";
    private string texturePropertyName = "_MainTex";

    private bool includeSubfoldersForTarget = false;
    private bool includeSubfoldersForSource = true;
    private bool moveTextureToTargetFolder = false;
    private bool moveInsteadOfCopy = true;
    private bool enableSmartPrefixMatch = true;
    private string customPrefixToStrip = "";

    private Vector2 scrollPos;
    private List<MatchPreviewItem> previewItems = new List<MatchPreviewItem>();
    private bool hasScanned = false;

    [Serializable]
    private class MatchPreviewItem
    {
        public Material targetMaterial;
        public string targetMaterialPath;
        public Material sourceMaterial;
        public string sourceMaterialPath;
        public Texture2D referencedTexture;
        public string texturePath;
        public string matchType; // "Exact", "Similar", "None"
        public bool selected = true;
    }

    [MenuItem("Tools/1. Material Ref Texture Matcher")]
    public static void ShowWindow()
    {
        var window = GetWindow<MaterialTextureMatcherWindow>("Mat Ref Matcher");
        window.minSize = new Vector2(750, 500);
        window.InitDefaultFolders();
    }

    [MenuItem("Assets/Tools/1. Match Texture from Reference Materials", false, 2000)]
    private static void OpenFromContextMenu()
    {
        var window = GetWindow<MaterialTextureMatcherWindow>("Mat Ref Matcher");
        window.minSize = new Vector2(750, 500);
        window.InitDefaultFolders();

        if (Selection.activeObject != null)
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!AssetDatabase.IsValidFolder(path))
            {
                path = Path.GetDirectoryName(path)?.Replace("\\", "/");
            }

            if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
            {
                window.SetTargetFolder(path);
            }
        }
        window.ScanAndPreview();
    }

    private void InitDefaultFolders()
    {
        if (AssetDatabase.IsValidFolder(targetMaterialFolderPath))
        {
            targetMaterialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(targetMaterialFolderPath);
        }
        if (AssetDatabase.IsValidFolder(sourceMaterialFolderPath))
        {
            sourceMaterialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(sourceMaterialFolderPath);
        }
    }

    private void SetTargetFolder(string path)
    {
        targetMaterialFolderPath = path;
        targetMaterialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);

        // Auto-detect subfolder "Materials" if it exists inside the selected folder
        string autoMaterialsSubfolder = $"{path.TrimEnd('/')}/Materials";
        if (AssetDatabase.IsValidFolder(autoMaterialsSubfolder))
        {
            sourceMaterialFolderPath = autoMaterialsSubfolder;
            sourceMaterialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(autoMaterialsSubfolder);
        }
    }

    private void OnEnable()
    {
        InitDefaultFolders();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Tool 1: Gán lại Texture cho Material từ Folder Material gốc (Ref)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "1. Chọn Folder chứa Material cần gán lại Texture (Target Folder).\n" +
            "2. Chọn Folder chứa Material gốc có sẵn Texture ref (Source Material Folder - mặc định tự nhận diện subfolder 'Materials').\n" +
            "3. Tool sẽ quét Material có tên tương tự ở Folder nguồn -> lấy Texture ref đó gán cho Material đích (không tạo thêm folder mới).",
            MessageType.Info);

        EditorGUILayout.Space(4);

        // --- FOLDER CONFIGURATION ---
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("1. Cấu hình Đường dẫn (Folders)", EditorStyles.boldLabel);

        // Target Material Folder
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        targetMaterialFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            "Folder Material cần gán", targetMaterialFolderAsset, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck() && targetMaterialFolderAsset != null)
        {
            string path = AssetDatabase.GetAssetPath(targetMaterialFolderAsset);
            if (AssetDatabase.IsValidFolder(path))
                SetTargetFolder(path);
        }
        if (GUILayout.Button("Chọn...", GUILayout.Width(65)))
        {
            string selected = EditorUtility.OpenFolderPanel("Chọn Folder chứa Material cần gán", targetMaterialFolderPath, "");
            if (!string.IsNullOrEmpty(selected))
            {
                string rel = ToAssetPath(selected);
                if (!string.IsNullOrEmpty(rel) && AssetDatabase.IsValidFolder(rel))
                {
                    SetTargetFolder(rel);
                }
                else
                {
                    EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn một thư mục nằm bên trong Assets của Project!", "OK");
                }
            }
        }
        if (GUILayout.Button("Lấy đang chọn", GUILayout.Width(100)))
        {
            UseCurrentSelectionForTargetFolder();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        targetMaterialFolderPath = EditorGUILayout.TextField("   Đường dẫn đích:", targetMaterialFolderPath);
        includeSubfoldersForTarget = EditorGUILayout.ToggleLeft("Quét cả folder con", includeSubfoldersForTarget, GUILayout.Width(140));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);

        // Source Material Folder (where reference materials live)
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        sourceMaterialFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            "Folder Material gốc (Ref)", sourceMaterialFolderAsset, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck() && sourceMaterialFolderAsset != null)
        {
            string path = AssetDatabase.GetAssetPath(sourceMaterialFolderAsset);
            if (AssetDatabase.IsValidFolder(path))
                sourceMaterialFolderPath = path;
        }
        if (GUILayout.Button("Chọn...", GUILayout.Width(65)))
        {
            string selected = EditorUtility.OpenFolderPanel("Chọn Folder Material gốc (có sẵn Texture ref)", sourceMaterialFolderPath, "");
            if (!string.IsNullOrEmpty(selected))
            {
                string rel = ToAssetPath(selected);
                if (!string.IsNullOrEmpty(rel) && AssetDatabase.IsValidFolder(rel))
                {
                    sourceMaterialFolderPath = rel;
                    sourceMaterialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(rel);
                }
                else
                {
                    EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn một thư mục nằm bên trong Assets của Project!", "OK");
                }
            }
        }
        if (GUILayout.Button("Subfolder 'Materials'", GUILayout.Width(130)))
        {
            string sub = $"{targetMaterialFolderPath.TrimEnd('/')}/Materials";
            sourceMaterialFolderPath = sub;
            if (AssetDatabase.IsValidFolder(sub))
                sourceMaterialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(sub);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        sourceMaterialFolderPath = EditorGUILayout.TextField("   Đường dẫn nguồn:", sourceMaterialFolderPath);
        includeSubfoldersForSource = EditorGUILayout.ToggleLeft("Quét cả folder con", includeSubfoldersForSource, GUILayout.Width(140));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(4);

        // --- OPTIONS ---
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("2. Tùy chọn Xử lý & So khớp (Options)", EditorStyles.boldLabel);

        texturePropertyName = EditorGUILayout.TextField("Shader Texture Property:", texturePropertyName);

        moveTextureToTargetFolder = EditorGUILayout.ToggleLeft(
            "Kéo (Move/Copy) file Texture sang nằm chung với Folder chứa Material đích (Không tạo folder mới)",
            moveTextureToTargetFolder);

        if (moveTextureToTargetFolder)
        {
            EditorGUI.indentLevel++;
            moveInsteadOfCopy = EditorGUILayout.ToggleLeft("Di chuyển (Move) thay vì Copy", moveInsteadOfCopy);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(2);
        enableSmartPrefixMatch = EditorGUILayout.ToggleLeft(
            "Hỗ trợ khớp tên Material tương tự (Tự động bỏ tiền tố/hậu tố nếu không trùng tên 100%)",
            enableSmartPrefixMatch);

        if (enableSmartPrefixMatch)
        {
            customPrefixToStrip = EditorGUILayout.TextField(
                new GUIContent("   Tiền tố cắt thủ công (Tùy chọn):", "Để trống sẽ tự động nhận diện, hoặc nhập tiền tố cụ thể cần bỏ qua"),
                customPrefixToStrip);
        }

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6);

        // --- ACTION BUTTONS ---
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.35f, 0.7f, 1f);
        if (GUILayout.Button("1. Quét & Xem Trước (Scan)", GUILayout.Height(32)))
        {
            ScanAndPreview();
        }

        int matchedCount = previewItems.Count(x => x.referencedTexture != null && x.selected);
        GUI.enabled = hasScanned && matchedCount > 0;
        GUI.backgroundColor = new Color(0.4f, 0.9f, 0.4f);
        if (GUILayout.Button($"2. Thực Hiện Gán Texture ({matchedCount} Materials)", GUILayout.Height(32)))
        {
            ExecuteMatchingAndMoving();
        }
        GUI.backgroundColor = Color.white;
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        // --- PREVIEW LIST ---
        if (hasScanned)
        {
            EditorGUILayout.Space(6);
            int totalMats = previewItems.Count;
            int foundMats = previewItems.Count(x => x.referencedTexture != null);
            int missingMats = totalMats - foundMats;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                $"Kết quả quét: Tổng {totalMats} Material đích | Tìm thấy Texture Ref: {foundMats} | Không có Texture Ref: {missingMats}",
                EditorStyles.boldLabel);

            if (foundMats > 0)
            {
                if (GUILayout.Button("Chọn tất cả", GUILayout.Width(85)))
                {
                    foreach (var item in previewItems)
                        if (item.referencedTexture != null) item.selected = true;
                }
                if (GUILayout.Button("Bỏ chọn", GUILayout.Width(75)))
                {
                    foreach (var item in previewItems)
                        item.selected = false;
                }
            }
            EditorGUILayout.EndHorizontal();

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
            foreach (var item in previewItems)
            {
                EditorGUILayout.BeginHorizontal("helpbox");
                using (new EditorGUI.DisabledScope(item.referencedTexture == null))
                {
                    item.selected = EditorGUILayout.Toggle(item.selected, GUILayout.Width(20));
                }

                // Target Material
                EditorGUILayout.ObjectField(item.targetMaterial, typeof(Material), false, GUILayout.Width(210));
                EditorGUILayout.LabelField("<-", GUILayout.Width(20));

                if (item.sourceMaterial != null)
                {
                    // Source Material
                    EditorGUILayout.ObjectField(item.sourceMaterial, typeof(Material), false, GUILayout.Width(210));
                    EditorGUILayout.LabelField("->", GUILayout.Width(20));

                    if (item.referencedTexture != null)
                    {
                        GUI.color = Color.green;
                        EditorGUILayout.LabelField($"[{item.matchType}]", GUILayout.Width(85));
                        GUI.color = Color.white;
                        EditorGUILayout.ObjectField(item.referencedTexture, typeof(Texture2D), false);
                    }
                    else
                    {
                        GUI.color = new Color(1f, 0.75f, 0.3f);
                        EditorGUILayout.LabelField("[Material gốc chưa gắn Texture]", EditorStyles.miniLabel);
                        GUI.color = Color.white;
                    }
                }
                else
                {
                    GUI.color = new Color(1f, 0.5f, 0.5f);
                    EditorGUILayout.LabelField("[Không tìm thấy Material gốc tương ứng]", EditorStyles.miniLabel);
                    GUI.color = Color.white;
                }

                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
    }

    private void UseCurrentSelectionForTargetFolder()
    {
        if (Selection.activeObject != null)
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!AssetDatabase.IsValidFolder(path))
            {
                path = Path.GetDirectoryName(path)?.Replace("\\", "/");
            }
            if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
            {
                SetTargetFolder(path);
            }
        }
    }

    private void ScanAndPreview()
    {
        previewItems.Clear();
        hasScanned = false;

        if (!AssetDatabase.IsValidFolder(targetMaterialFolderPath))
        {
            EditorUtility.DisplayDialog("Lỗi", $"Folder chứa Material cần gán không tồn tại:\n{targetMaterialFolderPath}", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(sourceMaterialFolderPath))
        {
            EditorUtility.DisplayDialog("Lỗi", $"Folder chứa Material gốc (Ref) không tồn tại:\n{sourceMaterialFolderPath}", "OK");
            return;
        }

        string normTargetFolder = targetMaterialFolderPath.Replace("\\", "/").TrimEnd('/');
        string normSourceFolder = sourceMaterialFolderPath.Replace("\\", "/").TrimEnd('/');

        // 1. Collect all source materials in sourceMaterialFolderPath
        string[] sourceMatGuids = AssetDatabase.FindAssets("t:Material", new[] { normSourceFolder });
        Dictionary<string, string> exactSourceMatDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        List<KeyValuePair<string, string>> allSourceMats = new List<KeyValuePair<string, string>>();

        foreach (string guid in sourceMatGuids)
        {
            string matPath = AssetDatabase.GUIDToAssetPath(guid);
            string dir = Path.GetDirectoryName(matPath)?.Replace("\\", "/").TrimEnd('/');

            if (!includeSubfoldersForSource && !string.Equals(dir, normSourceFolder, StringComparison.OrdinalIgnoreCase))
                continue;

            string matName = Path.GetFileNameWithoutExtension(matPath);
            if (!exactSourceMatDict.ContainsKey(matName))
            {
                exactSourceMatDict[matName] = matPath;
            }
            allSourceMats.Add(new KeyValuePair<string, string>(matName, matPath));
        }

        // 2. Collect all target materials in targetMaterialFolderPath
        string[] targetMatGuids = AssetDatabase.FindAssets("t:Material", new[] { normTargetFolder });
        string folderName = Path.GetFileName(normTargetFolder);

        foreach (string guid in targetMatGuids)
        {
            string targetMatPath = AssetDatabase.GUIDToAssetPath(guid);
            string dir = Path.GetDirectoryName(targetMatPath)?.Replace("\\", "/").TrimEnd('/');

            if (!includeSubfoldersForTarget && !string.Equals(dir, normTargetFolder, StringComparison.OrdinalIgnoreCase))
                continue;

            // Avoid matching a material to itself if sourceMaterialFolderPath is inside targetMaterialFolderPath
            if (targetMatPath.StartsWith(normSourceFolder + "/", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(normTargetFolder, normSourceFolder, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Material targetMat = AssetDatabase.LoadAssetAtPath<Material>(targetMatPath);
            if (targetMat == null) continue;

            string targetMatName = Path.GetFileNameWithoutExtension(targetMatPath);
            string matchedSourceMatPath = null;
            string matchType = "None";

            // A. Try 100% Exact Name Match
            if (exactSourceMatDict.TryGetValue(targetMatName, out string exactCandidatePath) &&
                !string.Equals(exactCandidatePath, targetMatPath, StringComparison.OrdinalIgnoreCase))
            {
                matchedSourceMatPath = exactCandidatePath;
                matchType = "Exact";
            }
            // B. Try Similar / Prefix Stripped Name Match
            else if (enableSmartPrefixMatch)
            {
                var candidates = GetCandidateNames(targetMatName, folderName, customPrefixToStrip);
                foreach (string candidate in candidates)
                {
                    if (exactSourceMatDict.TryGetValue(candidate, out string candPath) &&
                        !string.Equals(candPath, targetMatPath, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedSourceMatPath = candPath;
                        matchType = "Similar";
                        break;
                    }
                }

                if (string.IsNullOrEmpty(matchedSourceMatPath))
                {
                    foreach (var kvp in allSourceMats)
                    {
                        if (string.Equals(kvp.Value, targetMatPath, StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (kvp.Key.IndexOf(targetMatName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            targetMatName.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matchedSourceMatPath = kvp.Value;
                            matchType = "Similar";
                            break;
                        }
                    }
                }
            }

            Material sourceMat = null;
            Texture2D refTex = null;
            string refTexPath = null;

            if (!string.IsNullOrEmpty(matchedSourceMatPath))
            {
                sourceMat = AssetDatabase.LoadAssetAtPath<Material>(matchedSourceMatPath);
                if (sourceMat != null)
                {
                    refTex = ExtractReferenceTexture(sourceMat);
                    if (refTex != null)
                    {
                        refTexPath = AssetDatabase.GetAssetPath(refTex);
                    }
                }
            }

            previewItems.Add(new MatchPreviewItem
            {
                targetMaterial = targetMat,
                targetMaterialPath = targetMatPath,
                sourceMaterial = sourceMat,
                sourceMaterialPath = matchedSourceMatPath,
                referencedTexture = refTex,
                texturePath = refTexPath,
                matchType = matchType,
                selected = refTex != null
            });
        }

        hasScanned = true;
    }

    private Texture2D ExtractReferenceTexture(Material mat)
    {
        if (mat == null) return null;

        if (!string.IsNullOrEmpty(texturePropertyName) && mat.HasProperty(texturePropertyName))
        {
            Texture tex = mat.GetTexture(texturePropertyName);
            if (tex is Texture2D t2d) return t2d;
        }

        if (mat.HasProperty("_MainTex"))
        {
            Texture tex = mat.GetTexture("_MainTex");
            if (tex is Texture2D t2d) return t2d;
        }

        if (mat.HasProperty("_BaseMap"))
        {
            Texture tex = mat.GetTexture("_BaseMap");
            if (tex is Texture2D t2d) return t2d;
        }

        if (mat.mainTexture is Texture2D mainT2d)
        {
            return mainT2d;
        }

        SerializedObject so = new SerializedObject(mat);
        SerializedProperty texEnvs = so.FindProperty("m_SavedProperties.m_TexEnvs");
        if (texEnvs != null && texEnvs.isArray)
        {
            for (int i = 0; i < texEnvs.arraySize; i++)
            {
                SerializedProperty entry = texEnvs.GetArrayElementAtIndex(i);
                SerializedProperty first = entry.FindPropertyRelative("first");
                SerializedProperty texProp = entry.FindPropertyRelative("second.m_Texture");
                if (first != null && texProp != null && texProp.objectReferenceValue is Texture2D serializedTex)
                {
                    string propName = first.stringValue;
                    if (string.Equals(propName, texturePropertyName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(propName, "_MainTex", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(propName, "_BaseMap", StringComparison.OrdinalIgnoreCase))
                    {
                        return serializedTex;
                    }
                }
            }
        }

        return null;
    }

    private IEnumerable<string> GetCandidateNames(string matName, string folderName, string customPrefix)
    {
        List<string> candidates = new List<string>();

        if (!string.IsNullOrEmpty(customPrefix) && matName.StartsWith(customPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string stripped = matName.Substring(customPrefix.Length);
            if (!string.IsNullOrEmpty(stripped))
                candidates.Add(stripped);
        }

        if (!string.IsNullOrEmpty(folderName))
        {
            string token = folderName + "_";
            int idx = matName.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string stripped = matName.Substring(idx + token.Length);
                if (!string.IsNullOrEmpty(stripped) && !candidates.Contains(stripped))
                    candidates.Add(stripped);
            }
        }

        int underscoreIdx = matName.IndexOf('_');
        while (underscoreIdx >= 0 && underscoreIdx < matName.Length - 1)
        {
            string sub = matName.Substring(underscoreIdx + 1);
            if (!string.IsNullOrEmpty(sub) && !candidates.Contains(sub))
                candidates.Add(sub);
            underscoreIdx = matName.IndexOf('_', underscoreIdx + 1);
        }

        return candidates;
    }

    private void ExecuteMatchingAndMoving()
    {
        var itemsToProcess = previewItems
            .Where(x => x.selected && x.targetMaterial != null && x.referencedTexture != null && !string.IsNullOrEmpty(x.texturePath))
            .ToList();

        if (itemsToProcess.Count == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", "Không có Material nào hợp lệ được chọn để xử lý!", "OK");
            return;
        }

        int movedOrCopiedCount = 0;
        int assignedCount = 0;
        List<string> errors = new List<string>();

        Dictionary<string, string> processedTextureNewPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            AssetDatabase.StartAssetEditing();

            for (int i = 0; i < itemsToProcess.Count; i++)
            {
                var item = itemsToProcess[i];
                EditorUtility.DisplayProgressBar(
                    "Đang xử lý Material & Texture",
                    $"Đang xử lý {item.targetMaterial.name} ({i + 1}/{itemsToProcess.Count})...",
                    (float)i / itemsToProcess.Count);

                string currentTexPath = item.texturePath;
                string targetTexPath = currentTexPath;

                // Only move/copy directly into target material's existing folder if requested (NO new subfolder creation)
                if (moveTextureToTargetFolder)
                {
                    string matDir = Path.GetDirectoryName(item.targetMaterialPath)?.Replace("\\", "/");
                    if (!string.IsNullOrEmpty(matDir))
                    {
                        string fileName = Path.GetFileName(currentTexPath);
                        targetTexPath = $"{matDir}/{fileName}";

                        if (processedTextureNewPaths.TryGetValue(currentTexPath, out string alreadyMovedPath))
                        {
                            targetTexPath = alreadyMovedPath;
                        }
                        else if (!string.Equals(currentTexPath, targetTexPath, StringComparison.OrdinalIgnoreCase))
                        {
                            if (moveInsteadOfCopy)
                            {
                                if (File.Exists(targetTexPath))
                                {
                                    processedTextureNewPaths[currentTexPath] = targetTexPath;
                                }
                                else
                                {
                                    string moveError = AssetDatabase.MoveAsset(currentTexPath, targetTexPath);
                                    if (string.IsNullOrEmpty(moveError))
                                    {
                                        processedTextureNewPaths[currentTexPath] = targetTexPath;
                                        movedOrCopiedCount++;
                                    }
                                    else
                                    {
                                        errors.Add($"Không thể di chuyển '{currentTexPath}' -> '{targetTexPath}': {moveError}");
                                        targetTexPath = currentTexPath;
                                    }
                                }
                            }
                            else
                            {
                                if (!File.Exists(targetTexPath))
                                {
                                    if (AssetDatabase.CopyAsset(currentTexPath, targetTexPath))
                                    {
                                        processedTextureNewPaths[currentTexPath] = targetTexPath;
                                        movedOrCopiedCount++;
                                    }
                                    else
                                    {
                                        errors.Add($"Không thể copy '{currentTexPath}' -> '{targetTexPath}'");
                                        targetTexPath = currentTexPath;
                                    }
                                }
                            }
                        }
                    }
                }

                // Assign Texture to Target Material
                Texture2D finalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(targetTexPath);
                if (finalTex == null)
                {
                    finalTex = item.referencedTexture;
                }

                if (finalTex != null)
                {
                    Undo.RecordObject(item.targetMaterial, "Assign Ref Texture to Material");
                    AssignTextureToMaterial(item.targetMaterial, finalTex, texturePropertyName);
                    EditorUtility.SetDirty(item.targetMaterial);
                    assignedCount++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        string summary = $"Hoàn tất xử lý!\n\n- Đã gán Texture Ref cho: {assignedCount} Material";
        if (moveTextureToTargetFolder)
        {
            summary += $"\n- Đã {(moveInsteadOfCopy ? "di chuyển" : "sao chép")}: {movedOrCopiedCount} Texture";
        }

        if (errors.Count > 0)
        {
            summary += $"\n\nCó {errors.Count} lỗi xảy ra (xem Console để biết chi tiết).";
            foreach (string err in errors)
                Debug.LogWarning("[MaterialTextureMatcher] " + err);
        }

        EditorUtility.DisplayDialog("Kết quả", summary, "OK");
        ScanAndPreview();
    }

    public static void AssignTextureToMaterial(Material mat, Texture2D tex, string propName)
    {
        bool assigned = false;
        if (!string.IsNullOrEmpty(propName) && mat.HasProperty(propName))
        {
            mat.SetTexture(propName, tex);
            assigned = true;
        }

        if (mat.HasProperty("_MainTex") && propName != "_MainTex")
        {
            mat.SetTexture("_MainTex", tex);
            assigned = true;
        }
        else if (!assigned && mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", tex);
            assigned = true;
        }
        else if (!assigned)
        {
            mat.mainTexture = tex;
        }
    }

    private string ToAssetPath(string absolutePath)
    {
        if (string.IsNullOrEmpty(absolutePath)) return null;
        string normalizedAbs = absolutePath.Replace("\\", "/");
        string dataPath = Application.dataPath.Replace("\\", "/");

        if (normalizedAbs.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
        {
            return "Assets" + normalizedAbs.Substring(dataPath.Length);
        }
        return null;
    }
}
