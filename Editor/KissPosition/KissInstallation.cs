using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using static Akiiray.VRCAvatarToolkitPlus.Editor.ToolkitLanguage;

namespace Akiiray.VRCAvatarToolkitPlus.Editor
{
    internal static class KissInstallation
    {
        internal const string Real = "a90e23d40bb6e064396d2f03e861b899";
        internal const string Sound = "362b04ecce3eea44f8b99983c31b526a";
        internal const string WdOff = "4ca0ffe6677dbf044975d285bd7bb0d4";
        internal enum Outcome { Positioned, NeedsAdjustment, AlreadyInstalled, NoPosition, Failed }

        internal static GameObject[] Assets(bool sound)
        {
            var known = sound ? new[] { Sound, WdOff } : new[] { Real };
            return known.Concat(AssetDatabase.FindAssets((sound ? "KissSFX" : "RealKissSystem") + " t:Prefab"))
                .Distinct().Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".prefab"))
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p && Family(p, sound)).ToArray();
        }

        // Follow the asset's variant ancestry; internal base prefabs and optional accessories are not installers.
        static string[] Controllers(GameObject root)
        {
            return root.GetComponents<Component>().Where(c => c && c.GetType().FullName ==
                "nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator")
                .Select(c => new SerializedObject(c).FindProperty("animator")?.objectReferenceValue)
                .Select(c => c ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(c)) : "").ToArray();
        }
        static bool Signature(GameObject asset, bool sound)
        {
            if (!asset || asset.transform.parent) return false;
            var controllers = Controllers(asset);
            return sound ? controllers.Contains("dd625b1052819554dbb1c09d58f4081f") ||
                           controllers.Contains("43bbc785e34c5724db401fc766930974") :
                           controllers.Contains("04713653c060f4c449e332f21432b656") &&
                           controllers.Contains("b5b19a399d8b56047a61ba9b37aacfbe");
        }

        const string ActivatorGuid = "517f6511e445a124b8a4f29377589550";
        const string ActivatorController = "b0d99f4aaf8cec646ae0f396968432eb";

        internal static GameObject[] ActivatorAssets()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(ActivatorGuid));
            return asset ? new[] { asset } : Array.Empty<GameObject>();
        }

        internal static Transform[] Activators(VRCAvatarDescriptor avatar)
        {
            return avatar.GetComponentsInChildren<Transform>(true).Where(t =>
                t.GetComponentInParent<VRCAvatarDescriptor>(true) == avatar &&
                (Controllers(t.gameObject).Contains(ActivatorController) ||
                 PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                 AssetDatabase.AssetPathToGUID(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)) == ActivatorGuid)).ToArray();
        }

        internal static Outcome InstallActivator(VRCAvatarDescriptor avatar, GameObject asset, bool replace,
            bool check, out string detail, out bool replaced)
        {
            replaced = false;
            detail = L("編集モードで処理してください。");
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating || EditorApplication.isCompiling ||
                !avatar || KissGimmickPlacement.Resolve(avatar.gameObject) != avatar) return Outcome.Failed;
            detail = L("対応Prefabがありません。");
            if (!asset || !Controllers(asset).Contains(ActivatorController) ||
                asset.GetComponentsInChildren<Component>(true).Any(c => !c)) return Outcome.Failed;
            var animator = avatar.GetComponent<Animator>();
            var finger = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightIndexDistal) : null;
            detail = T("右人差し指の末節ボーンがありません。", "The right index distal bone is missing.");
            if (!finger || !finger.IsChildOf(avatar.transform)) return Outcome.Failed;
            var existing = Activators(avatar);
            detail = L("複数導入を検出。個別に確認してください。");
            if (existing.Length > 1) return Outcome.Failed;
            if (existing.Length == 1)
            {
                if (!replace) { detail = T("導入済み", "Already installed"); return Outcome.AlreadyInstalled; }
                var old = existing[0].gameObject;
                detail = L("削除するPrefabを特定できません。");
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(old) ||
                    AssetDatabase.AssetPathToGUID(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old)) != ActivatorGuid ||
                    old.GetComponentInChildren<VRCAvatarDescriptor>(true) || finger.IsChildOf(old.transform)) return Outcome.Failed;
            }
            detail = T("右人差し指の末節に配置できます。", "Ready to attach to the right index fingertip.");
            if (check) return Outcome.Positioned;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, finger);
                Undo.RegisterCreatedObjectUndo(instance, "Install RKSActivator");
                if (existing.Length == 1) Undo.DestroyObjectImmediate(existing[0].gameObject);
                replaced = existing.Length == 1;
                detail = T("右人差し指の末節に導入しました。", "Attached to the right index fingertip.");
                return Outcome.Positioned;
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        internal static bool IsWdOff(GameObject asset)
        {
            for (var p = asset; p; p = PrefabUtility.GetCorrespondingObjectFromSource(p))
                if (AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(p)) == WdOff) return true;
            return Controllers(asset).Contains("43bbc785e34c5724db401fc766930974");
        }

        internal static bool Family(GameObject asset, bool sound)
        {
            for (var p = asset; p; p = PrefabUtility.GetCorrespondingObjectFromSource(p))
            {
                if (p.transform.parent) continue;
                var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(p));
                if (sound ? guid == Sound || guid == WdOff : guid == Real) return true;
            }
            return Signature(asset, sound);
        }

        internal static string Validate(GameObject asset, bool sound)
        {
            if (!asset || !Family(asset, sound)) return L("対応Prefabがありません。");
            if (!Signature(asset, sound))
                return L("対応するMA用Animatorを確認できません。");
            var components = asset.GetComponentsInChildren<Component>(true);
            if (components.Any(c => !c)) return L("PrefabにMissing Scriptがあります。");
            if (!components.Any(c => c.GetType().FullName == "nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator"))
                return L("MA Merge Animatorを確認できません。");
            if (components.Count(c => KissGimmickPlacement.Primary(c, sound)) != 1)
                return L("主Contactがありません。");
            if (sound && !components.Any(c => c is AudioSource))
                return L("音源がありません。");
            if (sound)
            {
                var center = components.Single(c => KissGimmickPlacement.Primary(c, true)).transform;
                if (center == asset.transform || !KissGimmickPlacement.HasHeadProxy(center)) return L("Head への追従を確認できません。");
                var probe = new KissGimmickPlacement { Move = center };
                KissGimmickPlacement.InspectAudio(probe);
                if (probe.Problem != null) return probe.Problem;
            }
            foreach (var component in components)
            {
                string type = component.GetType().Name;
                if (type == "ModularAvatarMergeAnimator" &&
                    !new SerializedObject(component).FindProperty("animator")?.objectReferenceValue)
                    return L("MAのAnimator参照がありません。");
                if (component is AudioSource source && !source.clip)
                    return L("必要な音声クリップがありません。");
            }
            return null;
        }

        internal static Outcome Run(VRCAvatarDescriptor avatar, GameObject asset, bool sound, bool replace,
            bool automatic, bool fallback, KissFaceAnalysis.Result face, string analysisError, bool check,
            out string detail, out bool replaced)
        {
            replaced = false;
            detail = Validate(asset, sound);
            if (detail != null) return Outcome.Failed;
            if (!avatar || KissGimmickPlacement.Resolve(avatar.gameObject) != avatar || !KissFaceAnalysis.Head(avatar))
            {
                detail = L("HierarchyのHumanoid Headが必要です。");
                return Outcome.Failed;
            }
            var found = KissGimmickPlacement.Find(avatar, out _).Where(x => x.Sound == sound).ToList();
            var possibleRoots = avatar.GetComponentsInChildren<Transform>(true).Where(t =>
                t.GetComponentInParent<VRCAvatarDescriptor>(true) == avatar && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                Family(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject), sound)).ToArray();
            var roots = possibleRoots.Where(t => !possibleRoots.Any(parent => parent != t && t.IsChildOf(parent))).ToArray();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                detail = L("編集モードで処理してください。"); return Outcome.Failed;
            }
            if (roots.Length > 1 || found.Count > 1)
            {
                detail = L("複数導入を検出。個別に確認してください。"); return Outcome.Failed;
            }
            if (found.Any(x => x.Problem != null) || (roots.Length == 1 &&
                (found.Count != 1 || !found[0].Contact.transform.IsChildOf(roots[0]))))
            {
                detail = L("不完全・複数・未対応の構成です。Hierarchyを確認してください。");
                return Outcome.Failed;
            }
            if (found.Count == 0 && avatar.GetComponentsInChildren<Transform>(true).Any(t =>
                t.GetComponentInParent<VRCAvatarDescriptor>(true) == avatar &&
                t.name.StartsWith(sound ? "KissSFX" : "RealKissSystem", StringComparison.OrdinalIgnoreCase)))
            {
                detail = L("類似名の未対応構造があります。導入状況を確認してください。");
                return Outcome.Failed;
            }
            if (found.Count == 1 && !replace && !check)
            {
                detail = T("導入済み","Already installed"); return Outcome.AlreadyInstalled;
            }
            if (found.Count == 1 && replace && (roots.Length != 1 || roots[0] == avatar.transform ||
                roots[0].GetComponentInChildren<VRCAvatarDescriptor>(true)))
            {
                detail = L("削除するPrefabを特定できません。"); return Outcome.Failed;
            }
            var parent = sound ? avatar.transform : KissFaceAnalysis.Head(avatar);
            KissFaceAnalysis.CheckFrame(parent);
            bool positioned = automatic && face != null && (!sound || face.ReliableNose);
            detail = positioned ? L("自動調整可能") :
                analysisError ?? (automatic ? L("鼻先を識別できません。") : L("自動調整OFF"));
            if (check || (automatic && !positioned && !fallback))
                return positioned ? Outcome.Positioned : Outcome.NoPosition;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
                Undo.RegisterCreatedObjectUndo(instance, "Install Kiss Gimmick");
                var item = KissGimmickPlacement.Find(avatar, out _).SingleOrDefault(x =>
                    x.Sound == sound && x.Contact.transform.IsChildOf(instance.transform));
                if (item == null || item.Problem != null || !item.Move.IsChildOf(instance.transform) ||
                    (sound && (!item.Audio || !item.Audio.IsChildOf(instance.transform))))
                    throw new InvalidOperationException(item?.Problem ?? L("配置構造を確認できません。"));
                if (positioned) item.Apply(sound ? face.Nose : face.Surface);
                if (roots.Length == 1) Undo.DestroyObjectImmediate(roots[0].gameObject);
                Undo.FlushUndoRecordObjects();
                replaced = roots.Length == 1;
                detail = positioned ? L("自動調整して導入") : L("導入済み・要位置調整") + " — " + detail;
                return positioned ? Outcome.Positioned : Outcome.NeedsAdjustment;
            }
            catch
            {
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
