using static Akiiray.VRCAvatarToolkitPlus.Editor.ToolkitLanguage;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Akiiray.VRCAvatarToolkitPlus.Editor
{
    public static class ToolkitEditorUtility
    {
        internal static GameObject HierarchyField(GameObject current, string label = null)
        {
            var next = (GameObject)EditorGUILayout.ObjectField(label == null ? GUIContent.none : new GUIContent(label), current, typeof(GameObject), true);
            return next && (EditorUtility.IsPersistent(next) || !next.scene.IsValid()) ? current : next;
        }

        internal static void AddHierarchySelection(List<GameObject> slots, Func<GameObject, GameObject> resolve)
        {
            var roots = new HashSet<GameObject>(slots.Where(x => x).Select(resolve));
            foreach (var obj in Selection.gameObjects)
            {
                if (!obj || EditorUtility.IsPersistent(obj)) continue;
                var root = resolve(obj);
                if (!root || !roots.Add(root)) continue;
                int empty = slots.FindIndex(x => !x);
                if (empty >= 0) slots[empty] = root;
                else slots.Add(root);
            }
        }

        internal static void DrawHierarchySlots(List<GameObject> slots, Func<GameObject, GameObject> resolve, Action changed)
        {
            if (slots.Count == 0)
                slots.Add(null);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(L("検出対象（Hierarchyのアバター）"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(L("枠にHierarchy上のアバター、またはその子オブジェクトを入れてください。VRCAvatarDescriptorが見つかる親アバターを導入対象として扱います。"), MessageType.Info);

            for (int i = 0; i < slots.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope("box"))
                {
                    EditorGUILayout.LabelField((i + 1) + L("体目"), EditorStyles.boldLabel, GUILayout.Width(48));
                    EditorGUI.BeginChangeCheck();
                    slots[i] = HierarchyField(slots[i]);
                    if (EditorGUI.EndChangeCheck())
                        changed();

                    using (new EditorGUI.DisabledScope(slots.Count <= 1))
                    {
                        if (GUILayout.Button("−", GUILayout.Width(28)))
                        {
                            slots.RemoveAt(i);
                            changed();
                            GUI.FocusControl(null);
                            break;
                        }
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L("＋ 対象枠を追加")))
                {
                    slots.Add(null);
                    changed();
                }
                if (GUILayout.Button(L("選択中のHierarchyを追加")))
                {
                    AddHierarchySelection(slots, resolve);
                    changed();
                }
            }
        }

        public static bool IsPlayModeOrChanging(bool showDialog = true)
        {
            bool blocked = EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating;
            if (blocked && showDialog)
            {
                EditorUtility.DisplayDialog(
                    ToolkitConstants.ProductName,
                    L("Play中、コンパイル中、またはAsset更新中は実行できません。処理が終わってから再実行してください。"),
                    "OK"
                );
            }
            return blocked;
        }

        public static void SetDirtyWithPrefabSupport(UnityEngine.Object obj)
        {
            if (obj == null) return;

            EditorUtility.SetDirty(obj);

            GameObject go = null;
            if (obj is GameObject g) go = g;
            else if (obj is Component c) go = c.gameObject;

            if (go == null) return;

            var prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(go);
            if (prefabRoot != null)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(prefabRoot);
                EditorUtility.SetDirty(prefabRoot);
            }
        }

        public static bool ConfirmDangerousAction(string title, string message)
        {
            return EditorUtility.DisplayDialog(title, message, T("実行", "Run"), L("キャンセル"));
        }

        public static void SaveAndRefreshAssets()
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
