using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Akiiray.VRCAvatarToolkitPlus.Editor
{
    [InitializeOnLoad]
    internal static class ToolkitLanguage
    {
        const string Preference = "Akiiray.VRCAvatarToolkitPlus.Language";
        const string Root = "Tools/VRC Avatar Toolkit Plus/Language/";
        static readonly Dictionary<string,string[]> Titles = new Dictionary<string,string[]>
        {
            {"AkiirayAvatarSetupTool", new[]{"アバター導入","Toolkit Setup"}},
            {"KissSetupWindow", new[]{"Kissギミック導入","Kiss Gimmick Setup"}},
            {"KissPositionAdjusterWindow", new[]{"Kissギミック位置調整","Kiss Gimmick Position Adjuster"}},
            {"AvatarPreflightFixerWindow", new[]{"アバター事前修正","Avatar Preflight Fixer"}},
            {"VRCTextureStreamingMipmapSetupWindow", new[]{"テクスチャのミップマップ設定","Texture Streaming Mipmap"}},
            {"AvatarMaterialCopyWindow", new[]{"Prefabとマテリアルの複製","Prefab & Material Copy"}},
            {"VRCComponentDuplicateCleanerWindow", new[]{"重複コンポーネントの修正","Duplicate Component Cleaner"}},
            {"AvatarOptimizationSetupWindow", new[]{"旧導入ウィンドウ","Legacy Setup"}},
            {"AvatarOptimizationResultWindow", new[]{"導入結果","Setup Results"}},
            {"AvatarDebugReporter", new[]{"アバターデバッグレポート","Avatar Debug Reporter"}},
            {"AvatarDebugReportWindow", new[]{"デバッグレポート","Debug Report"}},
            {"AvatarSetupLogWindow", new[]{"アバター導入ログ","Avatar Setup Log"}},
            {"ToolkitLogWindow", new[]{"ログ","Toolkit Log"}}
        };
        static bool preference = EditorPrefs.GetString(Preference, "ja") == "ja";
        [System.ThreadStatic] static bool? renderLanguage;
        internal static bool Japanese => renderLanguage ?? preference;
        internal static TResult InLanguage<TResult>(bool japanese, System.Func<TResult> render)
        {
            var previous = renderLanguage;
            try { renderLanguage = japanese; return render(); }
            finally { renderLanguage = previous; }
        }

        internal static string T(string japanese, string english) => Japanese ? japanese : english;
        internal static string L(string japanese) => Japanese ? japanese : ToolkitText.English[japanese];
        static readonly Dictionary<string,string> Reverse = ReverseLabels();
        static Dictionary<string,string> ReverseLabels()
        {
            var labels = new Dictionary<string,string>();
            foreach (var pair in ToolkitText.English) labels[pair.Value] = pair.Key;
            return labels;
        }
        internal static string Display(string text)
        {
            if (text == null) return null;
            var labels = Japanese ? Reverse : ToolkitText.English;
            return labels.TryGetValue(text, out var result) ? result : text;
        }
        internal static void Title(EditorWindow window)
        {
            if (Titles.TryGetValue(window.GetType().Name, out var pair))
            {
                var value = T(pair[0], pair[1]);
                if (window.titleContent.text != value) window.titleContent = new GUIContent(value);
            }
        }
        internal static System.Enum Option(string label, System.Enum current)
        {
            var values = System.Enum.GetValues(current.GetType());
            var names = new string[values.Length];
            for (int i = 0; i < names.Length; i++) names[i] = OptionName(values.GetValue(i).ToString());
            return (System.Enum)values.GetValue(EditorGUILayout.Popup(label, System.Array.IndexOf(values, current), names));
        }
        static string OptionName(string value)
        {
            switch (value)
            {
                                case "SelectedFolder": return L("選択フォルダ");
                case "SelectedProjectPrefabs": return L("選択Prefab");
                case "SelectedHierarchyObjects": return L("選択Hierarchy");
                default: return ToolkitText.English.ContainsKey(value) ? L(value) : ObjectNames.NicifyVariableName(value);
            }
        }

        static void Set(string language)
        {
            preference = language == "ja";
            EditorPrefs.SetString(Preference, language);
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w.GetType().Assembly == typeof(ToolkitLanguage).Assembly) { Title(w); w.Repaint(); }
            SceneView.RepaintAll();
        }
        [MenuItem(Root + "日本語", false, 100)] static void Ja() => Set("ja");
        [MenuItem(Root + "English", false, 101)] static void En() => Set("en");
        [MenuItem(Root + "日本語", true)] static bool CheckJa() { Menu.SetChecked(Root+"日本語",Japanese); return true; }
        [MenuItem(Root + "English", true)] static bool CheckEn() { Menu.SetChecked(Root+"English",!Japanese); return true; }
    }
}
