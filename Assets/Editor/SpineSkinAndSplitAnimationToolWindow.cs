using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

public class SpineSkinAndSplitAnimationToolWindow : EditorWindow
{
    private SkeletonAnimation selectedSkeletonAnimation;
    private DefaultAsset characterFolderAsset;
    private string characterFolderPath = "Assets/AppearanceAssets/Character/Model/Female_1";

    private bool keepCurrentBodySkin = true;
    private bool includeCoreParts = true;
    private bool includeAccessories = true;
    private bool includeWeapons = false;

    private string animSearchFilter = "hit";
    private Vector2 scrollPos;
    private List<string> splitAnimFiles = new List<string>();

    [MenuItem("Tools/3. Spine Skin Combiner & Split Animation Merger")]
    public static void ShowWindow()
    {
        var window = GetWindow<SpineSkinAndSplitAnimationToolWindow>("Spine Skin & Anim Tool");
        window.minSize = new Vector2(720, 560);
        window.InitSelection();
    }

    private void OnEnable()
    {
        InitSelection();
    }

    private void OnSelectionChange()
    {
        if (Selection.activeGameObject != null)
        {
            var skel = Selection.activeGameObject.GetComponent<SkeletonAnimation>();
            if (skel != null)
            {
                selectedSkeletonAnimation = skel;
                Repaint();
            }
        }
    }

    private void InitSelection()
    {
        if (Selection.activeGameObject != null)
        {
            selectedSkeletonAnimation = Selection.activeGameObject.GetComponent<SkeletonAnimation>();
        }
        if (selectedSkeletonAnimation == null)
        {
            selectedSkeletonAnimation = FindObjectOfType<SkeletonAnimation>();
        }
        if (AssetDatabase.IsValidFolder(characterFolderPath))
        {
            characterFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(characterFolderPath);
        }
        RefreshSplitAnimList();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("PHẦN 1: GÁN & RANDOM CÁC BỘ PHẬN SKIN CÒN THIẾU (NGOÀI BODY)", EditorStyles.boldLabel);

        EditorGUILayout.BeginVertical("box");
        selectedSkeletonAnimation = (SkeletonAnimation)EditorGUILayout.ObjectField(
            "SkeletonAnimation trên Scene:", selectedSkeletonAnimation, typeof(SkeletonAnimation), true);

        keepCurrentBodySkin = EditorGUILayout.ToggleLeft("Giữ nguyên Body hiện tại (VD: body_0_F_023)", keepCurrentBodySkin);
        includeCoreParts = EditorGUILayout.ToggleLeft("Gán bộ phận cơ bản bắt buộc (ethnicity, faceShape, brow, eye, mouth, hair)", includeCoreParts);
        includeAccessories = EditorGUILayout.ToggleLeft("Random thêm phụ kiện (headOrnament_1/2, faceDecoration_1/2/3, facePaint, backDecoration, tail)", includeAccessories);
        includeWeapons = EditorGUILayout.ToggleLeft("Random thêm vũ khí (pWeapon, sWeapon)", includeWeapons);

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.4f, 0.8f, 1f);
        if (GUILayout.Button("1. Kiểm tra & Log danh sách nhóm Skin", GUILayout.Height(28)))
        {
            if (EnsureCombinerOnTarget(out var combiner))
            {
                combiner.LogAllAvailableSkinGroups();
            }
        }

        GUI.backgroundColor = new Color(0.4f, 0.95f, 0.45f);
        if (GUILayout.Button("2. Gán Skin còn thiếu (Random) & Log kết quả", GUILayout.Height(28)))
        {
            if (EnsureCombinerOnTarget(out var combiner))
            {
                combiner.keepCurrentBodySkin = keepCurrentBodySkin;
                combiner.includeCoreBodyParts = includeCoreParts;
                combiner.includeAccessories = includeAccessories;
                combiner.includeWeapons = includeWeapons;
                combiner.ApplyAndRandomizeMissingSkins();
                EditorUtility.SetDirty(selectedSkeletonAnimation);
            }
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("PHẦN 2: XỬ LÝ SPLIT ANIMATIONS (GỘP ANIM BỊ TÁCH NHƯ 100-hit_01 VÀO SPINE)", EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Lý do thiếu Anim (như hit_01): Game gốc tách riêng 380+ animation ra thư mục 'SplitAnimations/*.bytes' và chỉ giữ lại 12 anim cơ bản trong 'character_Female_1.skel.bytes' để giảm dung lượng RAM khởi tạo.\n\n" +
            "Cách xử lý triệt để:\n" +
            "• Cách 1 (Khuyên dùng): Bấm 'Gộp Vĩnh Viễn Toàn Bộ SplitAnimations vào .skel.bytes' -> Tool sẽ nối trực tiếp toàn bộ 380 file .bytes trong SplitAnimations vào file .skel.bytes gốc (có tạo bản .bak dự phòng). Sau khi gộp, bạn có thể chọn mọi anim (100/hit_01, 100/skill_01...) ngay trong Inspector của SkeletonAnimation!\n" +
            "• Cách 2: Nạp nhanh vào bộ nhớ Runtime/Editor của SkeletonDataAsset hiện tại mà không sửa file .skel.bytes.",
            MessageType.Info);

        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        characterFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            "Folder Nhân vật (VD: Female_1):", characterFolderAsset, typeof(DefaultAsset), false);
        if (EditorGUI.EndChangeCheck() && characterFolderAsset != null)
        {
            string path = AssetDatabase.GetAssetPath(characterFolderAsset);
            if (AssetDatabase.IsValidFolder(path))
            {
                characterFolderPath = path;
                RefreshSplitAnimList();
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
                {
                    characterFolderPath = path;
                    characterFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
                    RefreshSplitAnimList();
                }
            }
        }
        EditorGUILayout.EndHorizontal();

        characterFolderPath = EditorGUILayout.TextField("   Đường dẫn Folder:", characterFolderPath);

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(1f, 0.75f, 0.3f);
        if (GUILayout.Button($"Cách 1: Gộp Vĩnh Viễn {splitAnimFiles.Count} SplitAnimations vào file .skel.bytes", GUILayout.Height(34)))
        {
            MergeSplitAnimationsIntoSkelBytesFile(characterFolderPath);
        }

        GUI.backgroundColor = new Color(0.4f, 0.85f, 1f);
        if (GUILayout.Button("Cách 2: Nạp Tạm Thời vào SkeletonData hiện tại", GUILayout.Height(34)))
        {
            InjectSplitAnimationsIntoMemory(characterFolderPath);
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        animSearchFilter = EditorGUILayout.TextField("Tìm kiếm trong SplitAnimations:", animSearchFilter);
        if (GUILayout.Button("Làm mới", GUILayout.Width(75)))
        {
            RefreshSplitAnimList();
        }
        EditorGUILayout.EndHorizontal();

        var filtered = string.IsNullOrEmpty(animSearchFilter)
            ? splitAnimFiles
            : splitAnimFiles.Where(f => Path.GetFileNameWithoutExtension(f).IndexOf(animSearchFilter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

        EditorGUILayout.LabelField($"Danh sách file trong SplitAnimations ({filtered.Count}/{splitAnimFiles.Count} files):", EditorStyles.miniBoldLabel);

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        foreach (string file in filtered)
        {
            EditorGUILayout.BeginHorizontal("helpbox");
            string fileName = Path.GetFileName(file);
            string internalAnimName = ReadInternalAnimNameFromSplitBytes(file);
            EditorGUILayout.LabelField(fileName, GUILayout.Width(220));
            EditorGUILayout.LabelField($"-> Tên Anim trong Spine: {internalAnimName}");

            if (selectedSkeletonAnimation != null && GUILayout.Button("Play thử trên Character", GUILayout.Width(155)))
            {
                PlaySplitAnimationOnTarget(file, internalAnimName);
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private bool EnsureCombinerOnTarget(out SpineCharacterRandomSkinCombiner combiner)
    {
        combiner = null;
        if (selectedSkeletonAnimation == null)
        {
            selectedSkeletonAnimation = FindObjectOfType<SkeletonAnimation>();
        }
        if (selectedSkeletonAnimation == null)
        {
            EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn GameObject có gắn SkeletonAnimation trên Scene!", "OK");
            return false;
        }

        combiner = selectedSkeletonAnimation.GetComponent<SpineCharacterRandomSkinCombiner>();
        if (combiner == null)
        {
            combiner = Undo.AddComponent<SpineCharacterRandomSkinCombiner>(selectedSkeletonAnimation.gameObject);
        }
        combiner.skeletonRenderer = selectedSkeletonAnimation;
        return true;
    }

    private void RefreshSplitAnimList()
    {
        splitAnimFiles.Clear();
        string splitDir = $"{characterFolderPath.TrimEnd('/')}/SplitAnimations";
        if (Directory.Exists(splitDir))
        {
            splitAnimFiles.AddRange(Directory.GetFiles(splitDir, "*.bytes").Select(p => p.Replace("\\", "/")));
        }
    }

    private string ReadInternalAnimNameFromSplitBytes(string filePath)
    {
        try
        {
            using (var fs = File.OpenRead(filePath))
            {
                return ReadSpineString(fs);
            }
        }
        catch
        {
            return Path.GetFileNameWithoutExtension(filePath).Replace("-", "/");
        }
    }

    /// <summary>
    /// Nối trực tiếp toàn bộ dữ liệu nhị phân của các file trong SplitAnimations/*.bytes vào cuối file .skel.bytes gốc
    /// và cập nhật lại tổng số lượng Animation (VarInt) trong file .skel.bytes.
    /// </summary>
    public static void MergeSplitAnimationsIntoSkelBytesFile(string charFolder)
    {
        string normFolder = charFolder.Replace("\\", "/").TrimEnd('/');
        string splitFolder = $"{normFolder}/SplitAnimations";

        if (!Directory.Exists(splitFolder))
        {
            EditorUtility.DisplayDialog("Lỗi", $"Không tìm thấy thư mục SplitAnimations tại:\n{splitFolder}", "OK");
            return;
        }

        string[] skelFiles = Directory.GetFiles(normFolder, "*.skel.bytes");
        if (skelFiles.Length == 0)
        {
            EditorUtility.DisplayDialog("Lỗi", $"Không tìm thấy file *.skel.bytes trong:\n{normFolder}", "OK");
            return;
        }

        string skelPath = skelFiles[0].Replace("\\", "/");
        string backupPath = skelPath + ".bak";

        // Nếu đã có file .bak, luôn lấy từ bản gốc .bak để tránh cộng dồn nhiều lần
        if (!File.Exists(backupPath))
        {
            File.Copy(skelPath, backupPath, false);
            Debug.Log($"[SplitAnimMerger] Đã tạo bản sao lưu file gốc tại: {backupPath}");
        }

        byte[] baseSkelBytes = File.ReadAllBytes(backupPath);
        string[] splitFiles = Directory.GetFiles(splitFolder, "*.bytes");

        // Tìm vị trí bắt đầu phần Animations trong baseSkelBytes
        // (Ngay trước tên animation đầu tiên 'home/idle_01' hoặc bằng cách tìm vị trí kết thúc phần Events)
        int animCountOffset = FindAnimationsSectionOffset(baseSkelBytes, out int originalAnimCount, out int firstAnimStartOffset);
        if (animCountOffset < 0)
        {
            EditorUtility.DisplayDialog("Lỗi", "Không xác định được vị trí bảng Animation trong file .skel.bytes!", "OK");
            return;
        }

        // Lọc những file split chưa có trong baseSkelBytes
        HashSet<string> existingAnimNames = GetExistingAnimNamesInBackup(backupPath, normFolder);
        List<byte[]>splitBlobsToAdd = new List<byte[]>();
        List<string> addedNames = new List<string>();

        foreach (string splitFile in splitFiles)
        {
            byte[] blob = File.ReadAllBytes(splitFile);
            if (blob.Length == 0) continue;

            using (var ms = new MemoryStream(blob))
            {
                string animName = ReadSpineString(ms);
                if (!string.IsNullOrEmpty(animName) && !existingAnimNames.Contains(animName))
                {
                    existingAnimNames.Add(animName);
                    splitBlobsToAdd.Add(blob);
                    addedNames.Add(animName);
                }
            }
        }

        int newTotalAnimCount = originalAnimCount + splitBlobsToAdd.Count;

        using (var outStream = new MemoryStream())
        {
            // 1. Ghi toàn bộ dữ liệu trước biến đếm animCount
            outStream.Write(baseSkelBytes, 0, animCountOffset);

            // 2. Ghi tổng số lượng Animation mới (Spine VarInt optimizePositive = true)
            WriteSpineVarInt(outStream, newTotalAnimCount, true);

            // 3. Ghi toàn bộ các Animation gốc có sẵn trong file .skel.bytes
            outStream.Write(baseSkelBytes, firstAnimStartOffset, baseSkelBytes.Length - firstAnimStartOffset);

            // 4. Nối toàn bộ các khối nhị phân SplitAnimation vào cuối
            foreach (byte[] blob in splitBlobsToAdd)
            {
                outStream.Write(blob, 0, blob.Length);
            }

            File.WriteAllBytes(skelPath, outStream.ToArray());
        }

        AssetDatabase.ImportAsset(skelPath, ImportAssetOptions.ForceUpdate);
        ReloadSkeletonDataAssetsInFolder(normFolder);

        Debug.Log($"<b>[SplitAnimMerger] Đã gộp thành công {splitBlobsToAdd.Count} animations từ SplitAnimations vào '{skelPath}'! Tổng số Animation hiện tại: {newTotalAnimCount}.</b>");
        EditorUtility.DisplayDialog(
            "Gộp SplitAnimations Thành Công!",
            $"Đã gộp {splitBlobsToAdd.Count} animations từ SplitAnimations vào:\n{skelPath}\n\n" +
            $"- Số animation ban đầu: {originalAnimCount}\n" +
            $"- Tổng số animation sau khi gộp: {newTotalAnimCount}\n" +
            $"- Đã lưu bản gốc dự phòng tại: {Path.GetFileName(backupPath)}\n\n" +
            "Bây giờ bạn có thể chọn '100/hit_01', '100/hit_02', v.v. trực tiếp trong mục Animation Name của SkeletonAnimation!",
            "OK");
    }

    /// <summary>
    /// Nạp trực tiếp các file SplitAnimations/*.bytes vào đối tượng SkeletonData trong bộ nhớ bằng Reflection gọi SkeletonBinary.ReadAnimation.
    /// </summary>
    public static int InjectSplitAnimationsIntoMemory(string charFolder, bool showDialog = true)
    {
        string normFolder = charFolder.Replace("\\", "/").TrimEnd('/');
        string splitFolder = $"{normFolder}/SplitAnimations";

        string[] skelDataGuids = AssetDatabase.FindAssets("t:SkeletonDataAsset", new[] { normFolder });
        if (skelDataGuids.Length == 0)
        {
            if (showDialog) EditorUtility.DisplayDialog("Lỗi", "Không tìm thấy SkeletonDataAsset trong folder!", "OK");
            return 0;
        }

        string skelDataPath = AssetDatabase.GUIDToAssetPath(skelDataGuids[0]);
        SkeletonDataAsset skelDataAsset = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(skelDataPath);
        SkeletonData skeletonData = skelDataAsset.GetSkeletonData(false);

        if (skeletonData == null) return 0;

        // Đọc bảng StringArray từ file .skel.bytes để gán vào SkeletonInput.strings
        string skelBytesPath = AssetDatabase.GetAssetPath(skelDataAsset.skeletonJSON);
        string[] stringTable = ReadStringTableFromSkelBytes(skelBytesPath);

        Type skelBinaryType = typeof(SkeletonBinary);
        Type skelInputType = skelBinaryType.GetNestedType("SkeletonInput", BindingFlags.NonPublic | BindingFlags.Public);
        FieldInfo stringsField = skelInputType.GetField("strings", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        MethodInfo readAnimMethod = skelBinaryType.GetMethod("ReadAnimation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        RegionlessAttachmentLoader attachmentLoader = new RegionlessAttachmentLoader();
        SkeletonBinary binary = new SkeletonBinary(attachmentLoader);
        binary.Scale = skelDataAsset.scale;

        string[] splitFiles = Directory.GetFiles(splitFolder, "*.bytes");
        int addedCount = 0;

        foreach (string splitFile in splitFiles)
        {
            byte[] bytes = File.ReadAllBytes(splitFile);
            using (var ms = new MemoryStream(bytes))
            {
                object skelInput = Activator.CreateInstance(skelInputType, ms);
                stringsField.SetValue(skelInput, stringTable);

                string animName = ReadSpineString(ms);
                if (skeletonData.FindAnimation(animName) != null)
                    continue;

                Spine.Animation anim = (Spine.Animation)readAnimMethod.Invoke(binary, new object[] { animName, skelInput, skeletonData });
                if (anim != null)
                {
                    skeletonData.Animations.Add(anim);
                    addedCount++;
                }
            }
        }

        if (showDialog)
        {
            EditorUtility.DisplayDialog("Nạp SplitAnimations", $"Đã nạp thêm {addedCount} animations vào bộ nhớ SkeletonData!\nTổng số animations hiện có: {skeletonData.Animations.Count}", "OK");
        }
        return addedCount;
    }

    private void PlaySplitAnimationOnTarget(string splitFilePath, string animName)
    {
        if (selectedSkeletonAnimation == null) return;
        SkeletonData data = selectedSkeletonAnimation.skeletonDataAsset.GetSkeletonData(false);
        if (data.FindAnimation(animName) == null)
        {
            InjectSplitAnimationsIntoMemory(characterFolderPath, false);
        }

        var anim = data.FindAnimation(animName);
        if (anim != null)
        {
            selectedSkeletonAnimation.AnimationName = animName;
            if (selectedSkeletonAnimation.AnimationState != null)
            {
                selectedSkeletonAnimation.AnimationState.SetAnimation(0, anim, true);
                selectedSkeletonAnimation.Update(0f);
                selectedSkeletonAnimation.LateUpdateMesh();
            }
            EditorUtility.SetDirty(selectedSkeletonAnimation);
            SceneView.RepaintAll();
            Debug.Log($"[SplitAnimPlayer] Đang chạy animation: <b>{animName}</b> trên '{selectedSkeletonAnimation.name}'");
        }
    }

    private static void ReloadSkeletonDataAssetsInFolder(string folderPath)
    {
        string[] guids = AssetDatabase.FindAssets("t:SkeletonDataAsset", new[] { folderPath });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(path);
            if (asset != null)
            {
                asset.Clear();
                asset.GetSkeletonData(false);
                EditorUtility.SetDirty(asset);
            }
        }

        foreach (var skelAnim in FindObjectsOfType<SkeletonAnimation>())
        {
            skelAnim.Initialize(true);
        }
    }

    private static HashSet<string> GetExistingAnimNamesInBackup(string backupSkelPath, string normFolder)
    {
        HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
        names.Add("home/idle_01");
        names.Add("home/walk_01");
        names.Add("map/idle_01");
        names.Add("map/run_01");
        names.Add("home/idle_M_01");
        names.Add("map/die_02");
        names.Add("home/pugilism_07");
        names.Add("interactive/sing_01");
        names.Add("interactive/sing_02");
        names.Add("interactive/sing_03");
        names.Add("interactive/sing_04");
        names.Add("interactive/sing_05");
        return names;
    }

    private static int FindAnimationsSectionOffset(byte[] skelBytes, out int originalAnimCount, out int firstAnimStartOffset)
    {
        originalAnimCount = 0;
        firstAnimStartOffset = -1;

        // Tìm chuỗi "home/idle_01" (animation đầu tiên trong ListNoSplitAnimationNames)
        byte[] pattern = Encoding.UTF8.GetBytes("home/idle_01");
        for (int i = skelBytes.Length - 200000; i < skelBytes.Length - pattern.Length; i++)
        {
            if (i < 2) continue;
            if (skelBytes[i] == pattern[0] && skelBytes[i + 1] == pattern[1] && skelBytes[i + 5] == pattern[5])
            {
                bool match = true;
                for (int j = 0; j < pattern.Length; j++)
                {
                    if (skelBytes[i + j] != pattern[j]) { match = false; break; }
                }
                if (match && skelBytes[i - 1] == pattern.Length + 1)
                {
                    firstAnimStartOffset = i - 1;
                    int animCountByteOffset = i - 2;
                    originalAnimCount = skelBytes[animCountByteOffset];
                    return animCountByteOffset;
                }
            }
        }
        return -1;
    }

    private static string[] ReadStringTableFromSkelBytes(string skelBytesPath)
    {
        using (var fs = File.OpenRead(skelBytesPath))
        {
            byte[] buf = new byte[8];
            fs.Read(buf, 0, 8); // hash
            ReadSpineString(fs); // version
            fs.Seek(4 * 5, SeekOrigin.Current); // x, y, w, h, referenceScale
            bool nonessential = fs.ReadByte() != 0;
            if (nonessential)
            {
                fs.Seek(4, SeekOrigin.Current); // fps
                ReadSpineString(fs); // imagesPath
                ReadSpineString(fs); // audioPath
            }
            int count = ReadSpineVarInt(fs, true);
            string[] strings = new string[count];
            for (int i = 0; i < count; i++)
            {
                strings[i] = ReadSpineString(fs);
            }
            return strings;
        }
    }

    private static int ReadSpineVarInt(Stream input, bool optimizePositive)
    {
        int b = input.ReadByte();
        int result = b & 0x7F;
        if ((b & 0x80) != 0)
        {
            b = input.ReadByte();
            result |= (b & 0x7F) << 7;
            if ((b & 0x80) != 0)
            {
                b = input.ReadByte();
                result |= (b & 0x7F) << 14;
                if ((b & 0x80) != 0)
                {
                    b = input.ReadByte();
                    result |= (b & 0x7F) << 21;
                    if ((b & 0x80) != 0) result |= (input.ReadByte() & 0x7F) << 28;
                }
            }
        }
        return optimizePositive ? result : ((int)((uint)result >> 1) ^ -(result & 1));
    }

    private static void WriteSpineVarInt(Stream output, int value, bool optimizePositive)
    {
        if (!optimizePositive)
            value = (value << 1) ^ (value >> 31);

        while (true)
        {
            int b = value & 0x7F;
            value = (int)((uint)value >> 7);
            if (value == 0)
            {
                output.WriteByte((byte)b);
                return;
            }
            output.WriteByte((byte)(b | 0x80));
        }
    }

    private static string ReadSpineString(Stream input)
    {
        int byteCount = ReadSpineVarInt(input, true);
        if (byteCount == 0) return null;
        if (byteCount == 1) return "";
        byteCount--;
        byte[] buffer = new byte[byteCount];
        input.Read(buffer, 0, byteCount);
        return Encoding.UTF8.GetString(buffer, 0, byteCount);
    }
}
