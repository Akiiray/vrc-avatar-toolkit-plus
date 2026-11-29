using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using static Akiiray.VRCAvatarToolkitPlus.Editor.ToolkitLanguage;

namespace Akiiray.VRCAvatarToolkitPlus.Editor
{
    internal sealed class KissSetupWindow : EditorWindow
    {
        [SerializeField] List<GameObject> slots = new List<GameObject>();
        readonly List<VRCAvatarDescriptor> targets = new List<VRCAvatarDescriptor>();
        static readonly string[] Names = { "RealKissSystem", "JustKissSFX", "RKSActivator" };
        readonly bool[] enabledKinds = new bool[3], replace = new bool[3];
        readonly GameObject[][] choices = new GameObject[3][];
        readonly string[][] choiceLabels = new string[3][];
        bool ma;
        readonly int[] indices = new int[3];
        readonly HashSet<(VRCAvatarDescriptor avatar, int kind)> needsAdjustment = new HashSet<(VRCAvatarDescriptor, int)>();
        bool automatic = true, fallback = true;
        Vector2 scroll;
        string report;
        readonly List<(string avatar, int kind, KissInstallation.Outcome outcome, string detail)> checkResults =
            new List<(string, int, KissInstallation.Outcome, string)>();
        bool lastWasCheck;

        [MenuItem("Tools/VRC Avatar Toolkit Plus/Avatar Setup/Kiss Gimmick Setup", false, 1)]
        static void Open() => GetWindow<KissSetupWindow>();
        readonly Dictionary<VRCAvatarDescriptor, int[]> installed = new Dictionary<VRCAvatarDescriptor, int[]>();
        void OnEnable()
        {
            if (slots.Count == 0) ToolkitEditorUtility.AddHierarchySelection(slots, ResolveRoot);
            RefreshCounts();
            Refresh();
            EditorApplication.hierarchyChanged += RefreshCounts;
            Undo.undoRedoPerformed += RefreshCounts;
        }
        void OnDisable()
        {
            EditorApplication.hierarchyChanged -= RefreshCounts;
            Undo.undoRedoPerformed -= RefreshCounts;
        }
        void RefreshCounts()
        {
            targets.Clear();
            targets.AddRange(slots.Select(KissGimmickPlacement.Resolve).Where(a => a).Distinct());
            installed.Clear();
            foreach (var a in targets.Where(a => a))
            {
                var matches = KissGimmickPlacement.Find(a, out _);
                installed[a] = new[] { matches.Count(x => !x.Sound && x.Problem == null),
                    matches.Count(x => x.Sound && x.Problem == null), KissInstallation.Activators(a).Length };
            }
            Repaint();
        }
        void Refresh()
        {
            ma = ToolkitSelectionUtility.FindTypeByFullName("nadena.dev.modular_avatar.core.ModularAvatarBoneProxy") != null;
            for (int i = 0; i < Names.Length; i++)
            {
                var old = choices[i]?.ElementAtOrDefault(indices[i]);
                choices[i] = i == 2 ? KissInstallation.ActivatorAssets() : KissInstallation.Assets(i == 1);
                indices[i] = Mathf.Max(0, Array.IndexOf(choices[i], old));
                choiceLabels[i] = choices[i].Select(p =>
                    (i == 1 ? (KissInstallation.IsWdOff(p) ? "WD Off" : "Standard") + " — " : "") + AssetDatabase.GetAssetPath(p)).ToArray();
            }
            report = null;
        }
        static GameObject ResolveRoot(GameObject obj)
        {
            var descriptor = KissGimmickPlacement.Resolve(obj);
            return descriptor ? descriptor.gameObject : null;
        }

        void OnGUI()
        {
            Akiiray.VRCAvatarToolkitPlus.Editor.ToolkitLanguage.Title(this);
            using (var area = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = area.scrollPosition;
                EditorGUILayout.HelpBox(L("選択したHierarchyのアバターに、インポート済みのMA版Prefabを導入します。"), MessageType.Info);
                EditorGUI.BeginChangeCheck();
                ToolkitEditorUtility.DrawHierarchySlots(slots, ResolveRoot, () => { report = null; RefreshCounts(); });
                EditorGUILayout.LabelField(L("対象数"), targets.Count.ToString());

                EditorGUILayout.LabelField("Modular Avatar", ma ? L("検出済み") : T("未検出","Missing"));
                if (GUILayout.Button(L("Prefabを再検索"))) Refresh();
                for (int i = 0; i < Names.Length; i++)
                {
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        enabledKinds[i] = EditorGUILayout.ToggleLeft(Names[i], enabledKinds[i]);
                        EditorGUILayout.LabelField(L("導入済みアバター"),
                            installed.Count(entry => targets.Contains(entry.Key) && entry.Value[i] > 0) + " / " + targets.Count);
                        if (choices[i].Length == 0) EditorGUILayout.LabelField(L("対応Prefab未検出"));
                        else indices[i] = EditorGUILayout.Popup("Prefab", indices[i], choiceLabels[i]);
                        replace[i] = EditorGUILayout.ToggleLeft(L("導入済みの場合は削除して入れ直す"), replace[i]);
                    }
                }
                if (replace.Where((v,i) => v && enabledKinds[i]).Any())
                    EditorGUILayout.HelpBox(L("入れ直すと既存位置、Override、個別設定が失われます。"), MessageType.Warning);
                automatic = EditorGUILayout.ToggleLeft(L("自動位置調整して導入する"), automatic);
                using (new EditorGUI.DisabledScope(!automatic))
                    fallback = EditorGUILayout.ToggleLeft(L("自動位置調整に失敗してもPrefabを導入する"), fallback);
                if (EditorGUI.EndChangeCheck()) report = null;
                using (new EditorGUI.DisabledScope(!ma || targets.Count == 0 || !enabledKinds.Any(v => v)))
                {
                    if (GUILayout.Button(L("自動位置調整の可否を確認"))) Run(true);
                    if (GUILayout.Button(L("導入を実行")) &&
                        (!replace.Where((v,i) => v && enabledKinds[i]).Any() || EditorUtility.DisplayDialog(titleContent.text,
                        L("選択対象の既存ギミックを入れ直します。"),
                        T("実行","Install"), L("キャンセル")))) Run(false);
                }
                if (!string.IsNullOrEmpty(report))
                {
                    if (lastWasCheck)
                    {
                        EditorGUILayout.LabelField(T("直前の可否確認（導入時に再確認）", "Last placement check (checked again at installation)"), EditorStyles.boldLabel);
                        foreach (var row in checkResults)
                            EditorGUILayout.HelpBox(row.avatar + " / " + Names[row.kind] +
                                " — " + Display(row.detail), row.outcome == KissInstallation.Outcome.Positioned ? MessageType.Info : MessageType.Warning);
                    }
                    else EditorGUILayout.HelpBox(report, MessageType.Info);
                }
                if (GUILayout.Button(L("位置調整の詳細設定を開く")))
                    KissPositionAdjusterWindow.OpenTargets(targets, needsAdjustment.Select(item => item.avatar));
            }
        }

        void Run(bool check)
        {
            checkResults.Clear();
            lastWasCheck = check;
            var lines = new List<string>();
            var counts = new int[5];
            int replacements = 0, group = -1;
            if (!check) { Undo.IncrementCurrentGroup(); group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install Kiss Gimmicks"); }
            try
            {
                foreach (var avatar in targets)
                {
                    KissFaceAnalysis.Result face = null;
                    string error = null;
                    if ((automatic || check) && (enabledKinds[0] || enabledKinds[1]))
                        try { face = KissFaceAnalysis.Analyze(avatar); }
                        catch (Exception e) { error = e.Message; }
                    for (int i = 0; i < Names.Length; i++)
                    {
                        if (!enabledKinds[i]) continue;
                        KissInstallation.Outcome outcome;
                        string detail;
                        try
                        {
                            var asset = choices[i].ElementAtOrDefault(indices[i]);
                            bool replaced;
                            outcome = i == 2 ? KissInstallation.InstallActivator(avatar, asset, replace[i], check, out detail, out replaced) :
                                KissInstallation.Run(avatar, asset, i == 1, replace[i], automatic || check, fallback,
                                face, error, check, out detail, out replaced);
                            if (replaced) replacements++;
                        }
                        catch (Exception e) { outcome = KissInstallation.Outcome.Failed; detail = e.Message; }
                        counts[(int)outcome]++;
                        if (check) checkResults.Add((avatar.name, i, outcome, detail));
                        else if (outcome == KissInstallation.Outcome.NoPosition) detail = T("位置推定をスキップ", "Skipped placement") + " — " + detail;
                        else if (outcome == KissInstallation.Outcome.Failed) detail = L("失敗") + " — " + detail;
                        if (!check && outcome == KissInstallation.Outcome.NeedsAdjustment) needsAdjustment.Add((avatar, i));
                        if (!check && outcome == KissInstallation.Outcome.Positioned) needsAdjustment.Remove((avatar, i));
                        lines.Add(avatar.name + " / " + Names[i] + " — " + detail);
                    }
                }
            }
            finally { if (!check) Undo.CollapseUndoOperations(group); }
            if (!check) lines.Insert(0, string.Format(L("アバター {0}体。自動導入 {1}、Prefabのみ {2}、入れ直し {3}、導入済み {4}、位置推定スキップ {5}、失敗 {6} 件。"),
                targets.Count, counts[0], counts[1], replacements, counts[2], counts[3], counts[4]));
            if (!check) RefreshCounts();
            report = string.Join("\n", lines);
        }
    }
}
