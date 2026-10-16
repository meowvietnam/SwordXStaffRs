using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class MaterialTextureSuffixConverterWindow : EditorWindow
{
    private DefaultAsset materialFolderAsset;
    private DefaultAsset targetTextureFolderAsset;
    private string materialFolderPath = "Assets/AppearanceAssets/Character/Model/Female_1";
    private string targetTextureFolderPath = "Assets/AppearanceAssets/Character/Model/Female_1/Atlas/High";

    private string suffixToRemove = "_placeholder";
    private string suffixToAdd = "";
    private string texturePropertyName = "_MainTex";

    private bool includeSubfoldersForMaterials = false;
    private bool includeSubfoldersForTextures = true;
    private bool fallbackMatchByMaterialName = true;
    private bool renamePlaceholderIfHighMissing = false;

    private Vector2 scrollPos;
    private List<ConvertPreviewItem> previewItems = new List<ConvertPreviewItem>();
    private bool hasScanned = false;

    [Serializable]
    private class ConvertPreviewItem
    {
        public Material material;
        public string materialPath;
        public Texture2D currentTexture;
        public string currentTextureName;
        public string expectedTargetTexName;
        public Texture2D targetTexture;
        public string targetTexturePath;
        public string status; // "Found in High", "Already High", "Missing in High (Can Rename)", "No Current Tex"
        public bool selected = true;
    }

    [MenuItem("Tools/2. Convert Material Texture (_Placeholder -> High)")]
    public static void ShowWindow()
    {
        var window = GetWindow<MaterialTextureSuffixConverterWindow>("Tex Converter (High)");
        window.minSize = new Vector2(780, 520);
        window.InitDefaultFolders();
    }

    [MenuItem("Assets/Tools/2. Convert Material Textures (_Placeholder -> High)", false, 2001)]
    private static void OpenFromContextMenu()
    {
        var window = GetWindow<MaterialTextureSuffixConverterWindow>("Tex Converter (High)");
        window.minSize = new Vector2(780, 520);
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
                window.SetMaterialFolder(path);
            }
        }
        window.ScanAndPreview();
    }

    private void InitDefaultFolders()
    {
        if (AssetDatabase.IsValidFolder(materialFolderPath))
        {
            materialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(materialFolderPath);
        }
        if (AssetDatabase.IsValidFolder(targetTextureFolderPath))
        {
            targetTextureFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(targetTextureFolderPath);
        }
    }

    private void SetMaterialFolder(string path)
    {
        materialFolderPath = path;
        materialFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);

        // Auto-detect Atlas/High inside this folder or parent folder
        string candidateHigh1 = $"{path.TrimEnd('/')}/Atlas/High";
        if (AssetDatabase.IsValidFolder(candidateHigh1))
        {
            targetTextureFolderPath = candidateHigh1;
            targetTextureFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(candidateHigh1);
            return;
        }

        string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        if (!string.IsNullOrEmpty(parent))
        {
            string candidateHigh2 = $"{parent.TrimEnd('/')}/Atlas/High";
            if (AssetDatabase.IsValidFolder(candidateHigh2))
            {
                targetTextureFolderPath = candidateHigh2;
                targetTextureFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(candidateHigh2);
            }
        }
    }

    private void OnEnable()
    {
        InitDefaultFolders();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Tool 2: Convert Material Texture (_placeholder -> High Texture)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Chuyển đổi Texture hiện tại trên Material (VD: 'body_0_F_01_placeholder' trong folder Placeholder) " +
            "sang Texture tương ứng không có '_placeholder' ở cuối trong folder 'Atlas/High' (VD: 'body_0_F_01').\n" +
            "Giúp khắc phục lỗi 'Page missing material!' trên SpineAtlasAsset khi dùng chế độ Normal.",
            MessageType.Info);

        EditorGUILayout.Space(4);

        // --- FOLDERS ---
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("1. Cấu hình Đường dẫn (Folders)", EditorStyles.boldLabel);

        // Material Folder
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        materialFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            "Folder chứa Material", materialFolderAsset, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck() && materialFolderAsset != null)
        {
            string path = AssetDatabase.GetAssetPath(materialFolderAsset);
            if (AssetDatabase.IsValidFolder(path))
                SetMaterialFolder(path);
        }
        if (GUILayout.Button("Chọn...", GUILayout.Width(65)))
        {
            string selected = EditorUtility.OpenFolderPanel("Chọn Folder chứa Material", materialFolderPath, "");
            if (!string.IsNullOrEmpty(selected))
            {
                string rel = ToAssetPath(selected);
                if (!string.IsNullOrEmpty(rel) && AssetDatabase.IsValidFolder(rel))
                {
                    SetMaterialFolder(rel);
                }
                else
                {
                    EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn một thư mục nằm bên trong Assets của Project!", "OK");
                }
            }
        }
        if (GUILayout.Button("Lấy đang chọn", GUILayout.Width(100)))
        {
            if (Selection.activeObject != null)
            {
                string path = AssetDatabase.GetAssetPath(Selection.activeObject);
                if (!AssetDatabase.IsValidFolder(path))
                    path = Path.GetDirectoryName(path)?.Replace("\\", "/");
                if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
                    SetMaterialFolder(path);
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        materialFolderPath = EditorGUILayout.TextField("   Đường dẫn Material:", materialFolderPath);
        includeSubfoldersForMaterials = EditorGUILayout.ToggleLeft("Quét cả folder con", includeSubfoldersForMaterials, GUILayout.Width(140));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);

        // Target Texture Folder (High)
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        targetTextureFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            "Folder Texture mới (High)", targetTextureFolderAsset, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck() && targetTextureFolderAsset != null)
        {
            string path = AssetDatabase.GetAssetPath(targetTextureFolderAsset);
            if (AssetDatabase.IsValidFolder(path))
                targetTextureFolderPath = path;
        }
        if (GUILayout.Button("Chọn...", GUILayout.Width(65)))
        {
            string selected = EditorUtility.OpenFolderPanel("Chọn Folder Texture đích (VD: Atlas/High)", targetTextureFolderPath, "");
            if (!string.IsNullOrEmpty(selected))
            {
                string rel = ToAssetPath(selected);
                if (!string.IsNullOrEmpty(rel) && AssetDatabase.IsValidFolder(rel))
                {
                    targetTextureFolderPath = rel;
                    targetTextureFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(rel);
                }
                else
                {
                    EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn một thư mục nằm bên trong Assets của Project!", "OK");
                }
            }
        }
        if (GUILayout.Button("Auto 'Atlas/High'", GUILayout.Width(115)))
        {
            SetMaterialFolder(materialFolderPath);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        targetTextureFolderPath = EditorGUILayout.TextField("   Đường dẫn Texture mới:", targetTextureFolderPath);
        includeSubfoldersForTextures = EditorGUILayout.ToggleLeft("Quét cả folder con", includeSubfoldersForTextures, GUILayout.Width(140));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(4);

        // --- OPTIONS ---
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("2. Quy tắc Convert Tên Texture (Name Conversion)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        suffixToRemove = EditorGUILayout.TextField("Hậu tố cần bỏ (Không phân biệt hoa/thường):", suffixToRemove);
        suffixToAdd = EditorGUILayout.TextField("Hậu tố thêm vào (nếu có):", suffixToAdd);
        EditorGUILayout.EndHorizontal();

        texturePropertyName = EditorGUILayout.TextField("Shader Texture Property:", texturePropertyName);

        fallbackMatchByMaterialName = EditorGUILayout.ToggleLeft(
            "Nếu Material chưa có Texture, tự tìm trong folder High theo tên Material (bỏ tiền tố character_...)",
            fallbackMatchByMaterialName);

        renamePlaceholderIfHighMissing = EditorGUILayout.ToggleLeft(
            new GUIContent(
                "Tùy chọn phụ: Nếu file trong folder High bị thiếu (như body_0_F_002), đổi tên file _placeholder bỏ đuôi '_placeholder' để Spine Atlas không báo lỗi Missing",
                "Trong project có một số trang (như body_0_F_002..006) chỉ có file trong Placeholder mà không có trong High. Bật tùy chọn này sẽ đổi tên file Placeholder thành tên chuẩn để Spine Atlas nhận diện được."),
            renamePlaceholderIfHighMissing);

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6);

        // --- ACTIONS ---
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.35f, 0.7f, 1f);
        if (GUILayout.Button("1. Quét & Xem Trước (Scan)", GUILayout.Height(32)))
        {
            ScanAndPreview();
        }

        int actionableCount = previewItems.Count(x => x.selected && (x.targetTexture != null || (renamePlaceholderIfHighMissing && x.currentTexture != null && !string.IsNullOrEmpty(x.expectedTargetTexName))));
        GUI.enabled = hasScanned && actionableCount > 0;
        GUI.backgroundColor = new Color(0.4f, 0.9f, 0.4f);
        if (GUILayout.Button($"2. Thực Hiện Convert ({actionableCount} Materials)", GUILayout.Height(32)))
        {
            ExecuteConversion();
        }
        GUI.backgroundColor = Color.white;
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        // --- PREVIEW ---
        if (hasScanned)
        {
            EditorGUILayout.Space(6);
            int total = previewItems.Count;
            int foundHigh = previewItems.Count(x => x.targetTexture != null);
            int missingHigh = total - foundHigh;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                $"Kết quả: Tổng {total} Material | Có Texture trong High: {foundHigh} | Thiếu trong High: {missingHigh}",
                EditorStyles.boldLabel);

            if (total > 0)
            {
                if (GUILayout.Button("Chọn tất cả", GUILayout.Width(85)))
                {
                    foreach (var item in previewItems) item.selected = true;
                }
                if (GUILayout.Button("Bỏ chọn", GUILayout.Width(75)))
                {
                    foreach (var item in previewItems) item.selected = false;
                }
            }
            EditorGUILayout.EndHorizontal();

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
            foreach (var item in previewItems)
            {
                bool canAct = item.targetTexture != null || (renamePlaceholderIfHighMissing && item.currentTexture != null && !string.IsNullOrEmpty(item.expectedTargetTexName));
                EditorGUILayout.BeginHorizontal("helpbox");
                using (new EditorGUI.DisabledScope(!canAct))
                {
                    item.selected = EditorGUILayout.Toggle(item.selected, GUILayout.Width(20));
                }

                // Material
                EditorGUILayout.ObjectField(item.material, typeof(Material), false, GUILayout.Width(200));

                // Current Texture
                EditorGUILayout.ObjectField(item.currentTexture, typeof(Texture2D), false, GUILayout.Width(175));
                EditorGUILayout.LabelField("->", GUILayout.Width(20));

                if (item.targetTexture != null)
                {
                    GUI.color = Color.green;
                    EditorGUILayout.LabelField($"[{item.status}]", GUILayout.Width(105));
                    GUI.color = Color.white;
                    EditorGUILayout.ObjectField(item.targetTexture, typeof(Texture2D), false);
                }
                else
                {
                    GUI.color = new Color(1f, 0.65f, 0.25f);
                    EditorGUILayout.LabelField($"[Thiếu '{item.expectedTargetTexName}' trong folder High]", EditorStyles.miniLabel);
                    GUI.color = Color.white;
                }

                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
    }

    private void ScanAndPreview()
    {
        previewItems.Clear();
        hasScanned = false;

        if (!AssetDatabase.IsValidFolder(materialFolderPath))
        {
            EditorUtility.DisplayDialog("Lỗi", $"Folder chứa Material không tồn tại:\n{materialFolderPath}", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(targetTextureFolderPath))
        {
            EditorUtility.DisplayDialog("Lỗi", $"Folder chứa Texture mới (High) không tồn tại:\n{targetTextureFolderPath}", "OK");
            return;
        }

        string normMatFolder = materialFolderPath.Replace("\\", "/").TrimEnd('/');
        string normTexFolder = targetTextureFolderPath.Replace("\\", "/").TrimEnd('/');

        // 1. Index all textures in targetTextureFolderPath (e.g., Atlas/High)
        string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { normTexFolder });
        Dictionary<string, string> targetTexDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (string guid in texGuids)
        {
            string texPath = AssetDatabase.GUIDToAssetPath(guid);
            string dir = Path.GetDirectoryName(texPath)?.Replace("\\", "/").TrimEnd('/');
            if (!includeSubfoldersForTextures && !string.Equals(dir, normTexFolder, StringComparison.OrdinalIgnoreCase))
                continue;

            string texName = Path.GetFileNameWithoutExtension(texPath);
            if (!targetTexDict.ContainsKey(texName))
            {
                targetTexDict[texName] = texPath;
            }
        }

        // 2. Scan Materials in materialFolderPath
        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { normMatFolder });
        string folderName = Path.GetFileName(normMatFolder);

        foreach (string guid in matGuids)
        {
            string matPath = AssetDatabase.GUIDToAssetPath(guid);
            string dir = Path.GetDirectoryName(matPath)?.Replace("\\", "/").TrimEnd('/');
            if (!includeSubfoldersForMaterials && !string.Equals(dir, normMatFolder, StringComparison.OrdinalIgnoreCase))
                continue;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) continue;

            Texture2D currentTex = GetCurrentTexture(mat);
            string currentTexName = currentTex != null ? currentTex.name : "";
            string expectedName = "";

            if (!string.IsNullOrEmpty(currentTexName))
            {
                expectedName = ConvertTextureName(currentTexName, suffixToRemove, suffixToAdd);
            }
            else if (fallbackMatchByMaterialName)
            {
                expectedName = StripMaterialPrefix(mat.name, folderName);
            }

            string matchedTexPath = null;
            Texture2D matchedTex = null;
            string status = "Missing in High";

            if (!string.IsNullOrEmpty(expectedName) && targetTexDict.TryGetValue(expectedName, out matchedTexPath))
            {
                matchedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(matchedTexPath);
                if (currentTex != null && matchedTex == currentTex)
                    status = "Already High";
                else
                    status = "Found in High";
            }

            previewItems.Add(new ConvertPreviewItem
            {
                material = mat,
                materialPath = matPath,
                currentTexture = currentTex,
                currentTextureName = currentTexName,
                expectedTargetTexName = expectedName,
                targetTexture = matchedTex,
                targetTexturePath = matchedTexPath,
                status = status,
                selected = matchedTex != null || renamePlaceholderIfHighMissing
            });
        }

        hasScanned = true;
    }

    private string ConvertTextureName(string currentName, string removeSuffix, string addSuffix)
    {
        string result = currentName;
        if (!string.IsNullOrEmpty(removeSuffix) && result.EndsWith(removeSuffix, StringComparison.OrdinalIgnoreCase))
        {
            result = result.Substring(0, result.Length - removeSuffix.Length);
        }
        if (!string.IsNullOrEmpty(addSuffix))
        {
            result += addSuffix;
        }
        return result;
    }

    private string StripMaterialPrefix(string matName, string folderName)
    {
        if (!string.IsNullOrEmpty(folderName))
        {
            string token = folderName + "_";
            int idx = matName.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return matName.Substring(idx + token.Length);
            }
        }
        return matName;
    }

    private Texture2D GetCurrentTexture(Material mat)
    {
        if (!string.IsNullOrEmpty(texturePropertyName) && mat.HasProperty(texturePropertyName))
        {
            if (mat.GetTexture(texturePropertyName) is Texture2D t) return t;
        }
        if (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") is Texture2D mainT)
            return mainT;
        if (mat.mainTexture is Texture2D defaultT)
            return defaultT;
        return null;
    }

    private void ExecuteConversion()
    {
        var itemsToProcess = previewItems.Where(x => x.selected && x.material != null).ToList();
        if (itemsToProcess.Count == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", "Không có Material nào được chọn!", "OK");
            return;
        }

        int convertedToHighCount = 0;
        int renamedPlaceholderCount = 0;

        try
        {
            AssetDatabase.StartAssetEditing();

            for (int i = 0; i < itemsToProcess.Count; i++)
            {
                var item = itemsToProcess[i];
                EditorUtility.DisplayProgressBar(
                    "Converting Material Textures",
                    $"Đang xử lý {item.material.name} ({i + 1}/{itemsToProcess.Count})...",
                    (float)i / itemsToProcess.Count);

                if (item.targetTexture != null)
                {
                    Undo.RecordObject(item.material, "Convert Material Texture to High");
                    MaterialTextureMatcherWindow.AssignTextureToMaterial(item.material, item.targetTexture, texturePropertyName);
                    EditorUtility.SetDirty(item.material);
                    convertedToHighCount++;
                }
                else if (renamePlaceholderIfHighMissing && item.currentTexture != null && !string.IsNullOrEmpty(item.expectedTargetTexName))
                {
                    string curTexPath = AssetDatabase.GetAssetPath(item.currentTexture);
                    if (!string.IsNullOrEmpty(curTexPath) && !string.Equals(item.currentTexture.name, item.expectedTargetTexName, StringComparison.Ordinal))
                    {
                        string err = AssetDatabase.RenameAsset(curTexPath, item.expectedTargetTexName);
                        if (string.IsNullOrEmpty(err))
                        {
                            renamedPlaceholderCount++;
                        }
                    }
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

        // Also clear & reload any SpineAtlasAsset in the material folder so Inspector refreshes immediately
        RefreshSpineAtlasAssetsInFolder(materialFolderPath);

        string msg = $"Hoàn tất Convert Texture!\n\n- Đã gán sang Texture High cho: {convertedToHighCount} Material";
        if (renamedPlaceholderCount > 0)
        {
            msg += $"\n- Đã đổi tên (bỏ '{suffixToRemove}') cho: {renamedPlaceholderCount} Texture bị thiếu trong folder High";
        }

        EditorUtility.DisplayDialog("Kết quả", msg, "OK");
        ScanAndPreview();
    }

    private void RefreshSpineAtlasAssetsInFolder(string folderPath)
    {
        if (!AssetDatabase.IsValidFolder(folderPath)) return;
        string[] guids = AssetDatabase.FindAssets("t:SpineAtlasAsset", new[] { folderPath });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var atlasAsset = AssetDatabase.LoadAssetAtPath<Spine.Unity.SpineAtlasAsset>(path);
            if (atlasAsset != null)
            {
                atlasAsset.Clear();
                atlasAsset.GetAtlas();
                EditorUtility.SetDirty(atlasAsset);
            }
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
