using static Akiiray.VRCAvatarToolkitPlus.Editor.ToolkitLanguage;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Akiiray.VRCAvatarToolkitPlus.Editor
{
    internal sealed class KissPositionAdjusterWindow : EditorWindow
    {
        private sealed class Preview
        {
            internal KissGimmickPlacement Item;
            internal Vector3 Base, Target;
            internal bool Estimated;
            internal KissGimmickPlacement[] Wires;
        }

        private readonly HashSet<SceneView> mutedViews = new HashSet<SceneView>();
        private VRCAvatarDescriptor avatar;
        private readonly List<Preview> previews = new List<Preview>();
        private List<KissGimmickPlacement> candidates = new List<KissGimmickPlacement>();
        private readonly HashSet<KissGimmickPlacement> selected = new HashSet<KissGimmickPlacement>();
        private Vector2 scroll;
        private int basis, incomplete;
        private Func<string> message;
        private Func<string> evidence;
        private MessageType severity;
        private bool scanned;
        private Action validateLive;
        private double nextCheck;

        [MenuItem("Tools/VRC Avatar Toolkit Plus/Kiss Gimmick Position Adjuster", false, 2)]
        private static void Open()
        {
            var window = GetWindow<KissPositionAdjusterWindow>(L("Kissギミック位置調整"));
            window.minSize = new Vector2(330, 360);
            if (!window.avatar) window.SelectAvatar(Selection.activeGameObject);
        }

        private VRCAvatarDescriptor[] linked = Array.Empty<VRCAvatarDescriptor>();
        private HashSet<VRCAvatarDescriptor> pending = new HashSet<VRCAvatarDescriptor>();
        internal static void OpenTargets(IEnumerable<VRCAvatarDescriptor> avatars, IEnumerable<VRCAvatarDescriptor> pending)
        {
            var w = GetWindow<KissPositionAdjusterWindow>();
            w.linked = avatars.Where(a => a).Distinct().ToArray();
            w.pending = new HashSet<VRCAvatarDescriptor>(pending);
            if (w.linked.Length > 0) w.SelectAvatar(w.linked[0].gameObject);
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += DrawScene;
            Undo.undoRedoPerformed += Changed;
            EditorApplication.hierarchyChanged += Changed;
            EditorApplication.update += CheckLive;
            ObjectChangeEvents.changesPublished += OnObjectChanges;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawScene;
            Undo.undoRedoPerformed -= Changed;
            EditorApplication.hierarchyChanged -= Changed;
            EditorApplication.update -= CheckLive;
            ObjectChangeEvents.changesPublished -= OnObjectChanges;
            ClearPreview();
        }

        private void OnObjectChanges(ref ObjectChangeEventStream stream)
        {
            // エディタ側からの構成変更は再検出する。表情・ボーンの直接変更はスナップショットでも確認する。
            if (!scanned || !avatar) return;
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) == ObjectChangeKind.ChangeGameObjectOrComponentProperties)
                {
                    stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                    var obj = EditorUtility.InstanceIDToObject(change.instanceId);
                    var t = obj is Component c ? c.transform : (obj as GameObject)?.transform;
                    if (t && t.IsChildOf(avatar.transform)) { Changed(); return; }
                }
                if (stream.GetEventType(i) == ObjectChangeKind.ChangeAssetObjectProperties && avatar.VisemeSkinnedMesh)
                {
                    stream.GetChangeAssetObjectPropertiesEvent(i, out var change);
                    if (EditorUtility.InstanceIDToObject(change.instanceId) == avatar.VisemeSkinnedMesh.sharedMesh) { Changed(); return; }
                }
            }
        }

        private void Changed()
        {
            if (!scanned && previews.Count == 0) return;
            ClearPreview();
            candidates.Clear();
            selected.Clear();
            scanned = false;
            Show(L("構成が変更されました。対象を再検出してください。"), MessageType.Info);
        }

        private void Show(string text, MessageType severity)
        {
            message = () => Display(text);
            this.severity = severity;
            Repaint();
        }

        private void ClearPreview()
        {
            foreach (var view in mutedViews) if (view) view.drawGizmos = true;
            mutedViews.Clear();
            previews.Clear();
            validateLive = null;
            evidence = null;
            message = null;
            SceneView.RepaintAll();
        }

        private void SelectAvatar(GameObject target)
        {
            ClearPreview();
            avatar = KissGimmickPlacement.Resolve(target);
            Scan();
        }

        private void Scan()
        {
            ClearPreview();
            selected.Clear();
            candidates = avatar ? KissGimmickPlacement.Find(avatar, out incomplete) : new List<KissGimmickPlacement>();
            scanned = avatar;
            foreach (bool sound in new[] { false, true })
            {
                var group = candidates.Where(x => x.Sound == sound && x.Problem == null).ToArray();
                if (group.Length == 1) selected.Add(group[0]);
            }
            message = null;
        }

        private void OnGUI()
        {
            Akiiray.VRCAvatarToolkitPlus.Editor.ToolkitLanguage.Title(this);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField(L("Kissギミック位置調整"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(L("Hierarchy 上の導入済みギミックを検出し、Scene View で位置を確認してから適用します。"), MessageType.Info);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(T("対象アバター", "Target avatar"), EditorStyles.boldLabel);
            linked = linked.Where(a => a).ToArray();
            if (linked.Length > 1)
            {
                int old = Array.IndexOf(linked, avatar);
                int index = EditorGUILayout.Popup(L("導入対象"), old,
                    linked.Select(a => a.name + (pending.Contains(a) ? L(" (要位置調整)") : "")).ToArray());
                if (index >= 0 && index != old) SelectAvatar(linked[index].gameObject);
            }
            EditorGUI.BeginChangeCheck();
            var target = ToolkitEditorUtility.HierarchyField(avatar ? avatar.gameObject : null, L("アバター"));
            if (EditorGUI.EndChangeCheck()) SelectAvatar(target);
            if (GUILayout.Button(L("Hierarchy の現在選択から設定"))) SelectAvatar(Selection.activeGameObject);
            using (new EditorGUI.DisabledScope(!avatar))
                if (GUILayout.Button(L("ギミックを再検出"))) Scan();
            if (!avatar)
                EditorGUILayout.HelpBox(L("アバター、またはその子を選択してください。Prefab Asset と Prefab モードは対象外です。"), MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(L("調整対象"), EditorStyles.boldLabel);
            if (scanned && candidates.Count == 0)
                EditorGUILayout.HelpBox(L("対応する RealKissSystem または JustKissSFX の Contact が見つかりませんでした。"), MessageType.Info);
            if (scanned && incomplete > 0)
                EditorGUILayout.HelpBox(L("対応Prefabの参照がありますが、主 Contact または構成を確認できない個体があります。"), MessageType.Warning);
            foreach (var item in candidates)
            {
                if (!item.Contact) continue;
                using (new EditorGUI.DisabledScope(item.Problem != null))
                {
                    bool before = selected.Contains(item);
                    bool after = EditorGUILayout.ToggleLeft(item.Sound ? "JustKissSFX" : "RealKissSystem", before);
                    if (after != before)
                    {
                        if (after) selected.Add(item); else selected.Remove(item);
                        ClearPreview();
                    }
                }
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField(L("移動対象"), item.Move, typeof(Transform), true);
                if (item.Problem != null) EditorGUILayout.HelpBox(Display(item.Problem), MessageType.Warning);
                if (!item.Contact.gameObject.activeInHierarchy)
                    EditorGUILayout.HelpBox(L("このギミックは非アクティブです。適用後も非アクティブのままです。"), MessageType.Info);
            }
            if (candidates.Any(x => x.Sound))
            {
                int value = EditorGUILayout.Popup(L("JustKissSFX の配置基準"), basis,
                    new[] { L("鼻先候補（標準）"), L("鼻と口の中点"), L("口元候補") });
                if (value != basis)
                {
                    basis = value;
                    if (previews.Count != 0)
                    {
                        var offsets = previews.ToDictionary(p => p.Item, p => p.Target - p.Base);
                        Analyze();
                        foreach (var p in previews) if (offsets.TryGetValue(p.Item, out var delta)) p.Target = p.Base + delta;
                    }
                }
            }

            using (new EditorGUI.DisabledScope(!avatar || !scanned || selected.Count == 0))
                if (GUILayout.Button(L("自動位置推定"))) Analyze();

            if (message != null) EditorGUILayout.HelpBox(message(), severity);
            if (previews.Count > 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(L("Scene View プレビュー"), EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(evidence(), MessageType.Info);
                EditorGUILayout.LabelField(T("調整中はSceneの標準Gizmosを一時非表示にします。", "Standard Scene gizmos are hidden during preview."), EditorStyles.wordWrappedMiniLabel);
                foreach (var preview in previews)
                {
                    if (!preview.Item.Contact) continue;
                    EditorGUILayout.LabelField(preview.Item.Sound ? "JustKissSFX" : "RealKissSystem", EditorStyles.boldLabel);
                    var axes = avatar.transform.rotation;
                    var offset = Quaternion.Inverse(axes) * (preview.Target - preview.Base) * 1000f;
                    EditorGUILayout.LabelField(preview.Estimated ? L("基準：自動推定") : L("基準：現在位置"));
                    EditorGUI.BeginChangeCheck();
                    offset.x = Axis("X " + L("右"), offset.x);
                    offset.y = Axis("Y " + L("上"), offset.y);
                    offset.z = Axis("Z " + L("前"), offset.z);
                    if (EditorGUI.EndChangeCheck() && !float.IsNaN(offset.sqrMagnitude) && !float.IsInfinity(offset.sqrMagnitude))
                        preview.Target = preview.Base + axes * (offset * .001f);
                    if (GUILayout.Button(L("基準へリセット"))) preview.Target = preview.Base;
                    if (GUILayout.Button(L("現在位置へ戻す"))) preview.Target = preview.Item.Center;
                    if (GUI.changed) SceneView.RepaintAll();
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(L("プレビュー解除"))) ClearPreview();
                    if (GUILayout.Button(L("調整結果を適用"))) Apply();
                }
            }
            EditorGUILayout.EndScrollView();
        }

        static float Axis(string label, float value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label + " (mm)", GUILayout.Width(82));
                var input = EditorGUILayout.FloatField(value, GUILayout.Width(65));
                EditorGUI.BeginChangeCheck();
                var slide = GUILayout.HorizontalSlider(Mathf.Clamp(input, -30, 30), -30, 30);
                if (EditorGUI.EndChangeCheck()) input = slide;
                if (GUILayout.Button("−", GUILayout.Width(25))) { input -= .5f; GUI.changed = true; }
                if (GUILayout.Button("+", GUILayout.Width(25))) { input += .5f; GUI.changed = true; }
                return input;
            }
        }

        private void Analyze()
        {
            ClearPreview();
            try
            {
                KissFaceAnalysis.Result result = null;
                string failure = null;
                try { result = KissFaceAnalysis.Analyze(avatar); }
                catch (Exception e) { failure = e.Message; }
                foreach (var item in candidates.Where(selected.Contains))
                {
                    if (!item.Move || !item.Contact || item.Problem != null)
                        throw new InvalidOperationException(L("対象が変更されました。再検出してください。"));
                    KissFaceAnalysis.CheckFrame(item.Contact.transform);
                    KissFaceAnalysis.CheckFrame(item.Move);
                    if (item.Move.parent) KissFaceAnalysis.CheckFrame(item.Move.parent);
                    var position = result?.Surface ?? item.Center;
                    if (item.Sound && result != null)
                        position = basis == 2 ? result.Mouth : (basis == 1 || !result.ReliableNose ? result.Midpoint : result.Nose);
                    previews.Add(new Preview { Item = item, Wires = GetWires(item), Base = position, Target = item.Center, Estimated = result != null });
                }
                CaptureLiveState();
                if (result == null)
                {
                    evidence = () => L("現在位置を基準に手動調整できます。");
                    Show(failure, MessageType.Warning);
                    return;
                }
                bool fallback = !result.Projected && previews.Any(p => !p.Item.Sound);
                bool noseFallback = basis != 2 && !result.ReliableNose && previews.Any(p => p.Item.Sound);
                evidence = () => (ToolkitLanguage.Japanese ? $"{result.Visemes} 種類の Viseme の一致を使用。色付きのワイヤーが調整後のContactです。Scene View または数値欄で微調整できます。" : $"{result.Visemes} agreeing visemes. The wires show the proposed contacts. Adjust them in the scene or with the numeric controls.");
                var warnings = new List<string>();
                if (result.RebuiltNormals) warnings.Add("BakeMesh の法線が不足したため、三角形から正面を推定しました。");
                if (fallback) warnings.Add("RealKiss の前方表面を確認できないため、未投影の口元候補です。");
                if (noseFallback) warnings.Add("鼻先の突出を確認できないため、口元の上の仮点を使った中点候補です。");
                message = () => warnings.Count > 0 ? L("要確認。 ") + string.Join(" ", warnings.Select(key => L(key))) : L("推定できました。適用前に顔の正面と側面を確認してください。");
                severity = warnings.Count > 0 ? MessageType.Warning : MessageType.Info;
                SceneView.RepaintAll();
            }
            catch (Exception e)
            {
                ClearPreview();
                Show(e.Message, MessageType.Warning);
            }
        }

        private void CaptureLiveState()
        {
            var renderer = avatar.VisemeSkinnedMesh;
            var mesh = renderer ? renderer.sharedMesh : null;
            var head = KissFaceAnalysis.Head(avatar);
            var transforms = (renderer ? renderer.bones : Array.Empty<Transform>()).Concat(new[] { renderer ? renderer.transform : null, head, avatar.transform })
                .Concat(previews.SelectMany(p => new[] { p.Item.Move, p.Item.Contact.transform, p.Item.Audio }).Where(t => t))
                .Where(t => t).Distinct().ToArray();
            var matrices = transforms.Select(t => t.localToWorldMatrix).ToArray();
            var weights = Enumerable.Range(0, mesh ? mesh.blendShapeCount : 0).Select(i => renderer.GetBlendShapeWeight(i)).ToArray();
            var names = (avatar.VisemeBlendShapes ?? Array.Empty<string>()).ToArray();
            validateLive = () =>
            {
                if (!avatar || avatar.VisemeSkinnedMesh != renderer || (renderer && renderer.sharedMesh != mesh) ||
                    !names.SequenceEqual(avatar.VisemeBlendShapes ?? Array.Empty<string>()) ||
                    previews.Any(p => !p.Item.Move || !p.Item.Contact) ||
                    transforms.Where((t, i) => !t || t.localToWorldMatrix != matrices[i]).Any() ||
                    weights.Where((w, i) => w != renderer.GetBlendShapeWeight(i)).Any())
                    throw new InvalidOperationException(L("対象や顔の状態が変わりました。再解析してください。"));
            };
        }

        private void CheckLive()
        {
            if (validateLive == null || EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + .25;
            try { validateLive(); }
            catch (InvalidOperationException e)
            {
                ClearPreview();
                Show(e.Message, MessageType.Warning);
            }
        }

        private void Apply()
        {
            if (previews.Count == 0 || validateLive == null) return;
            try
            {
                validateLive();
                var current = KissGimmickPlacement.Find(avatar, out _);
                foreach (var p in previews)
                {
                    var match = current.Find(x => x.Contact == p.Item.Contact && x.Move == p.Item.Move);
                    if (match == null || match.Problem != null || match.Audio != p.Item.Audio ||
                        match.Center != p.Item.Center || match.Offset != p.Item.Offset ||
                        match.Constraint != p.Item.Constraint || KissGimmickPlacement.Resolve(match.Move.gameObject) != avatar ||
                        float.IsNaN(p.Target.sqrMagnitude) || float.IsInfinity(p.Target.sqrMagnitude))
                        throw new InvalidOperationException(L("適用条件が変わりました。再検出してください。"));
                    if (previews.Any(other => other != p && (p.Item.Move.IsChildOf(other.Item.Move) ||
                        (p.Item.Audio && p.Item.Audio == other.Item.Audio))))
                        throw new InvalidOperationException(L("移動対象が重なるため、個別に適用してください。"));
                }
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(L("Kissギミック位置調整"));
                try
                {
                    foreach (var p in previews) p.Item.Apply(p.Target);
                    Undo.FlushUndoRecordObjects();
                    Undo.CollapseUndoOperations(group);
                }
                catch
                {
                    Undo.FlushUndoRecordObjects();
                    Undo.RevertAllDownToGroup(group);
                    throw;
                }
                Scan();
                Show(L("アバターのインスタンスへ適用しました。Undo で元に戻せます。"), MessageType.Info);
            }
            catch (Exception e)
            {
                ClearPreview();
                Show(e.Message, MessageType.Error);
            }
        }

        private static KissGimmickPlacement[] GetWires(KissGimmickPlacement item)
        {
            var wires = new List<KissGimmickPlacement> { item };
            foreach (var component in item.Move.GetComponentsInChildren<Component>(true))
            {
                if (!component || component == item.Contact) continue;
                string type = component.GetType().Name;
                if (type != "VRCContactReceiver" && type != "VRCContactSender") continue;
                var data = new SerializedObject(component);
                var root = data.FindProperty("rootTransform")?.objectReferenceValue as Transform;
                if (root && !root.IsChildOf(item.Move)) continue;
                var radius = data.FindProperty("radius");
                var shape = data.FindProperty("shapeType");
                if (radius == null || shape == null || (shape.intValue != 0 && shape.intValue != 1)) continue;
                wires.Add(new KissGimmickPlacement {
                    Contact = root ? (Component)root : component,
                    Offset = data.FindProperty("position").vector3Value,
                    Rotation = data.FindProperty("rotation").quaternionValue,
                    Shape = shape.intValue, Radius = radius.floatValue,
                    Height = data.FindProperty("height")?.floatValue ?? 0
                });
            }
            return wires.ToArray();
        }

        private void DrawScene(SceneView view)
        {
            if (previews.Count > 0 && view.drawGizmos)
            {
                mutedViews.Add(view);
                view.drawGizmos = false;
            }
            foreach (var p in previews)
            {
                if (!p.Item.Contact || !p.Item.Move) continue;
                var current = p.Item.Center;
                var color = p.Item.Sound ? new Color(.3f, .75f, 1) : new Color(1, .45f, .65f);
                if (p.Estimated) Handles.Label(p.Base, L("推定"));
                foreach (var wire in p.Wires)
                    if (wire.Contact) DrawContact(wire, wire.Center + (p.Target - current), color);
                using (new Handles.DrawingScope(color))
                {
                    Handles.DrawDottedLine(current, p.Target, 4);
                    Handles.Label(p.Target, p.Item.Sound ? "JustKissSFX" : "RealKiss");
                    if (p.Item.Audio)
                    {
                        Vector3 audio = p.Item.AudioPosition;
                        Vector3 targetAudio = audio + (p.Target - current);
                        Handles.DrawDottedLine(audio, targetAudio, 4);
                        Handles.Label(targetAudio, L("音源"));
                        Handles.SphereHandleCap(0, targetAudio, Quaternion.identity, .008f, EventType.Repaint);
                    }
                    EditorGUI.BeginChangeCheck();
                    var target = Handles.PositionHandle(p.Target, avatar.transform.rotation);
                    if (EditorGUI.EndChangeCheck()) { p.Target = target; Repaint(); }
                }
            }
        }

        private static void DrawContact(KissGimmickPlacement item, Vector3 center, Color color)
        {
            var t = item.Contact.transform;
            using (new Handles.DrawingScope(color, Matrix4x4.TRS(center, t.rotation * item.Rotation, t.lossyScale)))
            {
                float r = item.Radius;
                if (item.Shape == 0)
                {
                    Handles.DrawWireDisc(Vector3.zero, Vector3.right, r);
                    Handles.DrawWireDisc(Vector3.zero, Vector3.up, r);
                    Handles.DrawWireDisc(Vector3.zero, Vector3.forward, r);
                    return;
                }
                var top = Vector3.up * Mathf.Max(0, item.Height * .5f - r);
                Handles.DrawWireDisc(top, Vector3.up, r);
                Handles.DrawWireDisc(-top, Vector3.up, r);
                foreach (var axis in new[] { Vector3.right, Vector3.forward })
                {
                    var normal = Vector3.Cross(axis, Vector3.up);
                    Handles.DrawWireArc(top, normal, axis, 180, r);
                    Handles.DrawWireArc(-top, -normal, axis, 180, r);
                    Handles.DrawLine(top + axis * r, -top + axis * r);
                    Handles.DrawLine(top - axis * r, -top - axis * r);
                }
            }
        }
    }
}
