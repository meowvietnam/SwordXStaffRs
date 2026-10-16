using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Spine;
using Spine.Unity;
using UnityEngine;

/// <summary>
/// Gắn script này lên GameObject có SkeletonAnimation (hoặc SkeletonGraphic).
/// Tự động phân nhóm toàn bộ Skin trong SkeletonData (ngoài body ra: hair, eye, brow, mouth, faceShape, ethnicity, headOrnament, weapon, v.v.),
/// giữ nguyên skin body hiện tại (hoặc random nếu chưa có), random các bộ phận còn thiếu có nhiều hơn 1 loại,
/// gộp thành 1 CombinedSkin gán cho Skeleton và log chi tiết ra Console.
/// </summary>
[ExecuteAlways]
public class SpineCharacterRandomSkinCombiner : MonoBehaviour
{
    [Header("Target Component (Tự động lấy nếu để trống)")]
    public SkeletonRenderer skeletonRenderer;

    [Header("Cấu hình bộ phận bắt buộc & tùy chọn")]
    [Tooltip("Giữ nguyên skin Body đang chọn ở Initial Skin (VD: body_0_F_023). Nếu tắt sẽ random cả Body.")]
    public bool keepCurrentBodySkin = true;

    [Tooltip("Gán các bộ phận cơ bản của nhân vật (hair, eye, brow, mouth, faceShape, ethnicity)")]
    public bool includeCoreBodyParts = true;

    [Tooltip("Gán thêm các phụ kiện trang trí (headOrnament_1, headOrnament_2, faceDecoration_1/2/3, facePaint, backDecoration, tail)")]
    public bool includeAccessories = true;

    [Tooltip("Gán thêm vũ khí (pWeapon, sWeapon)")]
    public bool includeWeapons = false;

    [Tooltip("Gán khi chạy Start() trong Play Mode")]
    public bool applyOnStart = false;

    [Header("Danh sách các Skin đang được gộp (Read-Only)")]
    [SerializeField] private List<string> appliedSkinNames = new List<string>();

    private static readonly HashSet<string> IgnoredSkins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "default",
        "emptySkin",
        "map_01",
        "performFace"
    };

    private static readonly HashSet<string> CoreCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "body",
        "hair",
        "eye",
        "brow",
        "mouth",
        "faceShape",
        "ethnicity"
    };

    private static readonly HashSet<string> AccessoryCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "headOrnament_1",
        "headOrnament_2",
        "faceDecoration_1",
        "faceDecoration_2",
        "faceDecoration_3",
        "facePaint",
        "backDecoration",
        "tail"
    };

    private static readonly HashSet<string> WeaponCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "pWeapon",
        "sWeapon"
    };

    private void Awake()
    {
        if (skeletonRenderer == null)
            skeletonRenderer = GetComponent<SkeletonRenderer>();
    }

    private void Start()
    {
        if (Application.isPlaying && applyOnStart)
        {
            ApplyAndRandomizeMissingSkins();
        }
    }

    [ContextMenu("1. Kiểm tra & Log toàn bộ nhóm Skin của Character")]
    public void LogAllAvailableSkinGroups()
    {
        if (!EnsureSkeletonInitialized(out SkeletonData skeletonData)) return;

        var groups = GroupSkinsByCategory(skeletonData);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"<b>[SpineSkinInspector] Nhân vật '{skeletonData.Name}' có tổng cộng {skeletonData.Skins.Count} skins, chia thành {groups.Count} nhóm bộ phận:</b>");

        foreach (var kvp in groups.OrderBy(k => k.Key))
        {
            string sample = string.Join(", ", kvp.Value.Take(5));
            if (kvp.Value.Count > 5) sample += $", ... (+{kvp.Value.Count - 5} loại nữa)";
            sb.AppendLine($"  • <b>{kvp.Key}</b> ({kvp.Value.Count} loại): {sample}");
        }

        Debug.Log(sb.ToString(), this);
    }

    [ContextMenu("2. Gán Skin còn thiếu (Giữ Body + Random bộ phận khác)")]
    public void ApplyAndRandomizeMissingSkins()
    {
        if (!EnsureSkeletonInitialized(out SkeletonData skeletonData)) return;

        var groups = GroupSkinsByCategory(skeletonData);
        appliedSkinNames.Clear();

        Skin combinedSkin = new Skin("Combined_Character_Skin");
        StringBuilder logBuilder = new StringBuilder();

        // 1. Xác định skin Body hiện tại
        string currentBodySkin = null;
        if (keepCurrentBodySkin)
        {
            if (!string.IsNullOrEmpty(skeletonRenderer.initialSkinName) &&
                skeletonRenderer.initialSkinName.StartsWith("body", StringComparison.OrdinalIgnoreCase))
            {
                currentBodySkin = skeletonRenderer.initialSkinName;
            }
            else if (skeletonRenderer.Skeleton?.Skin != null &&
                     skeletonRenderer.Skeleton.Skin.Name.StartsWith("body", StringComparison.OrdinalIgnoreCase))
            {
                currentBodySkin = skeletonRenderer.Skeleton.Skin.Name;
            }
        }

        logBuilder.AppendLine($"<b>[SpineCharacterRandomSkinCombiner] Đang gộp Skin cho '{gameObject.name}':</b>");

        // 2. Duyệt qua từng nhóm bộ phận
        foreach (var kvp in groups)
        {
            string category = kvp.Key;
            List<string> options = kvp.Value;
            if (options == null || options.Count == 0) continue;

            bool shouldInclude = false;
            if (CoreCategories.Contains(category)) shouldInclude = includeCoreBodyParts || category.Equals("body", StringComparison.OrdinalIgnoreCase);
            else if (AccessoryCategories.Contains(category)) shouldInclude = includeAccessories;
            else if (WeaponCategories.Contains(category)) shouldInclude = includeWeapons;
            else shouldInclude = includeAccessories;

            if (!shouldInclude) continue;

            string chosenSkinName = null;
            string note = "";

            if (category.Equals("body", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(currentBodySkin) && skeletonData.FindSkin(currentBodySkin) != null)
                {
                    chosenSkinName = currentBodySkin;
                    note = "(Giữ nguyên Body hiện tại)";
                }
                else
                {
                    chosenSkinName = options[UnityEngine.Random.Range(0, options.Count)];
                    note = $"(Random trong {options.Count} loại Body)";
                }
            }
            else
            {
                if (options.Count == 1)
                {
                    chosenSkinName = options[0];
                    note = "(Chỉ có 1 loại duy nhất)";
                }
                else
                {
                    chosenSkinName = options[UnityEngine.Random.Range(0, options.Count)];
                    note = $"(Random 1 trong {options.Count} loại)";
                }
            }

            if (!string.IsNullOrEmpty(chosenSkinName))
            {
                Skin partSkin = skeletonData.FindSkin(chosenSkinName);
                if (partSkin != null)
                {
                    combinedSkin.AddSkin(partSkin);
                    appliedSkinNames.Add(chosenSkinName);
                    logBuilder.AppendLine($"  + Bộ phận <b>[{category}]</b> -> Gán: <color=#44ff66>{chosenSkinName}</color> {note}");
                }
            }
        }

        // 3. Áp dụng CombinedSkin lên Skeleton và cập nhật Slots + Mesh
        Skeleton skeleton = skeletonRenderer.Skeleton;
        skeleton.SetSkin(combinedSkin);
        skeleton.SetSlotsToSetupPose();

        if (skeletonRenderer is SkeletonAnimation skelAnim && skelAnim.AnimationState != null)
        {
            skelAnim.AnimationState.Apply(skeleton);
        }

        skeletonRenderer.LateUpdateMesh();

        logBuilder.AppendLine($"<b>=> Tổng cộng đã gộp {appliedSkinNames.Count} bộ phận:</b> [{string.Join(", ", appliedSkinNames)}]");
        Debug.Log(logBuilder.ToString(), this);
    }

    private bool EnsureSkeletonInitialized(out SkeletonData skeletonData)
    {
        skeletonData = null;
        if (skeletonRenderer == null)
            skeletonRenderer = GetComponent<SkeletonRenderer>();

        if (skeletonRenderer == null || skeletonRenderer.skeletonDataAsset == null)
        {
            Debug.LogError("[SpineCharacterRandomSkinCombiner] Không tìm thấy SkeletonRenderer hoặc SkeletonDataAsset!", this);
            return false;
        }

        if (skeletonRenderer.Skeleton == null)
        {
            skeletonRenderer.Initialize(false);
        }

        skeletonData = skeletonRenderer.skeletonDataAsset.GetSkeletonData(false);
        return skeletonData != null;
    }

    public static Dictionary<string, List<string>> GroupSkinsByCategory(SkeletonData skeletonData)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (Skin skin in skeletonData.Skins)
        {
            string name = skin.Name;
            if (string.IsNullOrEmpty(name) || IgnoredSkins.Contains(name))
                continue;

            string category = GetCategoryFromSkinName(name);
            if (!result.TryGetValue(category, out List<string> list))
            {
                list = new List<string>();
                result[category] = list;
            }
            list.Add(name);
        }

        return result;
    }

    public static string GetCategoryFromSkinName(string skinName)
    {
        // Phân loại chuẩn theo quy ước đặt tên của Female_1 / Male_1
        if (skinName.StartsWith("body_", StringComparison.OrdinalIgnoreCase)) return "body";
        if (skinName.StartsWith("hair_", StringComparison.OrdinalIgnoreCase)) return "hair";
        if (skinName.StartsWith("eye_", StringComparison.OrdinalIgnoreCase)) return "eye";
        if (skinName.StartsWith("brow_", StringComparison.OrdinalIgnoreCase)) return "brow";
        if (skinName.StartsWith("mouth_", StringComparison.OrdinalIgnoreCase)) return "mouth";
        if (skinName.StartsWith("faceShape_", StringComparison.OrdinalIgnoreCase)) return "faceShape";
        if (skinName.StartsWith("ethnicity_", StringComparison.OrdinalIgnoreCase)) return "ethnicity";
        if (skinName.StartsWith("facePaint_", StringComparison.OrdinalIgnoreCase)) return "facePaint";
        if (skinName.StartsWith("faceDecoration_1_", StringComparison.OrdinalIgnoreCase)) return "faceDecoration_1";
        if (skinName.StartsWith("faceDecoration_2_", StringComparison.OrdinalIgnoreCase)) return "faceDecoration_2";
        if (skinName.StartsWith("faceDecoration_3_", StringComparison.OrdinalIgnoreCase)) return "faceDecoration_3";
        if (skinName.StartsWith("headOrnament_1_", StringComparison.OrdinalIgnoreCase)) return "headOrnament_1";
        if (skinName.StartsWith("headOrnament_2_", StringComparison.OrdinalIgnoreCase)) return "headOrnament_2";
        if (skinName.StartsWith("backDecoration", StringComparison.OrdinalIgnoreCase)) return "backDecoration";
        if (skinName.StartsWith("pWeapon_", StringComparison.OrdinalIgnoreCase)) return "pWeapon";
        if (skinName.StartsWith("sWeapon_", StringComparison.OrdinalIgnoreCase)) return "sWeapon";
        if (skinName.StartsWith("tail_", StringComparison.OrdinalIgnoreCase)) return "tail";

        int idx = skinName.IndexOf('_');
        return idx > 0 ? skinName.Substring(0, idx) : skinName;
    }
}
