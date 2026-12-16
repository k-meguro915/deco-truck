using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>道具をどのツールウィンドウに出すか。</summary>
public enum DekoToolKind { Scene, Data, Asset, Debug }

/// <summary>
/// 道具（引数の無い static 関数）を、ツールウィンドウのボタンにする印。メニュー項目（MenuItem）の代わりに付ける。
/// 付けるだけで、ウィンドウが自動で集めて並べる（ウィンドウの側は書き直さなくてよい）。
///   [DekoTool(DekoToolKind.Scene, "車庫", "UI を作る", 10, "足りない部品だけ足す", Scene = "Garage")]
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class DekoToolAttribute : Attribute
{
    public readonly DekoToolKind Kind;
    public readonly string Section;
    public readonly string Label;
    public readonly int Order;
    public readonly string Description;
    /// <summary>このまとまりのシーンの名前（ウィンドウに「開いている」かを出す）。</summary>
    public string Scene;
    /// <summary>再生中だけ押せる。</summary>
    public bool PlayOnly;
    /// <summary>オン・オフの道具なら、今オンかを返す static bool 関数の名前（同じクラス）。</summary>
    public string Checked;

    public DekoToolAttribute(DekoToolKind kind, string section, string label, int order, string description)
    {
        Kind = kind;
        Section = section;
        Label = label;
        Order = order;
        Description = description;
    }
}

/// <summary>
/// ツールウィンドウの共通の作り：上に検索、まとまり（Section）ごとに見出しとボタン・説明を並べる。
/// 道具は DekoToolAttribute の付いた関数を集める。押した道具は、描き終わってから実行する（ダイアログやシーンを開く道具のため）。
/// </summary>
public abstract class DekoToolWindow : EditorWindow
{
    protected abstract DekoToolKind Kind { get; }

    class Tool
    {
        public DekoToolAttribute info;
        public MethodInfo method;
        public MethodInfo checkedGetter;
    }

    List<KeyValuePair<string, List<Tool>>> sections;
    string search = "";
    Vector2 scroll;
    GUIStyle descStyle, headStyle;

    protected static void Open<T>(string title) where T : DekoToolWindow
    {
        T w = GetWindow<T>();
        w.titleContent = new GUIContent(title);
        w.minSize = new Vector2(420f, 240f);
        w.Show();
    }

    void OnEnable()
    {
        sections = null;
        EditorApplication.playModeStateChanged += Repaint;
        EditorSceneManagerHook(true);
    }

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= Repaint;
        EditorSceneManagerHook(false);
    }

    void Repaint(PlayModeStateChange _) { Repaint(); }
    void Repaint(Scene a, Scene b) { Repaint(); }
    void RepaintOpened(Scene s, UnityEditor.SceneManagement.OpenSceneMode m) { Repaint(); }

    void EditorSceneManagerHook(bool on)
    {
        if (on)
        {
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode += Repaint;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += RepaintOpened;
        }
        else
        {
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode -= Repaint;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened -= RepaintOpened;
        }
    }

    void Collect()
    {
        Dictionary<string, List<Tool>> bySection = new Dictionary<string, List<Tool>>();
        foreach (MethodInfo m in TypeCache.GetMethodsWithAttribute<DekoToolAttribute>())
        {
            if (!m.IsStatic || m.GetParameters().Length != 0) continue;
            DekoToolAttribute a = m.GetCustomAttribute<DekoToolAttribute>();
            if (a == null || a.Kind != Kind) continue;
            Tool t = new Tool { info = a, method = m };
            if (!string.IsNullOrEmpty(a.Checked))
                t.checkedGetter = m.DeclaringType.GetMethod(a.Checked, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            List<Tool> list;
            if (!bySection.TryGetValue(a.Section, out list)) bySection[a.Section] = list = new List<Tool>();
            list.Add(t);
        }
        sections = new List<KeyValuePair<string, List<Tool>>>();
        foreach (KeyValuePair<string, List<Tool>> kv in bySection)
        {
            kv.Value.Sort((x, y) => x.info.Order.CompareTo(y.info.Order));
            sections.Add(kv);
        }
        // まとまりは、中の道具のいちばん小さい Order の順
        sections.Sort((x, y) => x.Value[0].info.Order.CompareTo(y.Value[0].info.Order));
    }

    static bool SceneOpen(string name)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).name == name) return true;
        return false;
    }

    void OnGUI()
    {
        if (sections == null) Collect();
        if (descStyle == null)
        {
            descStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleLeft };
            headStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("並べ直す", EditorStyles.toolbarButton, GUILayout.Width(64f))) sections = null;
        }
        if (sections == null) return;

        scroll = EditorGUILayout.BeginScrollView(scroll);
        bool any = false;
        foreach (KeyValuePair<string, List<Tool>> sec in sections)
        {
            List<Tool> shown = sec.Value.FindAll(t => Matches(sec.Key, t));
            if (shown.Count == 0) continue;
            any = true;
            GUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(sec.Key, headStyle);
                GUILayout.FlexibleSpace();
                string scene = null;
                foreach (Tool t in sec.Value) if (!string.IsNullOrEmpty(t.info.Scene)) { scene = t.info.Scene; break; }
                if (scene != null)
                {
                    bool open = SceneOpen(scene);
                    Color c = GUI.contentColor;
                    GUI.contentColor = open ? new Color(0.45f, 0.85f, 0.5f) : new Color(0.7f, 0.7f, 0.7f);
                    GUILayout.Label(scene + (open ? "　開いている" : "　開いていない"), EditorStyles.miniLabel);
                    GUI.contentColor = c;
                }
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                foreach (Tool t in shown) DrawTool(t);
        }
        if (!any) EditorGUILayout.HelpBox("「" + search + "」に合う道具はありません。", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    bool Matches(string section, Tool t)
    {
        if (string.IsNullOrEmpty(search)) return true;
        string s = search.Trim();
        return section.Contains(s) || t.info.Label.Contains(s) || (t.info.Description ?? "").Contains(s);
    }

    void DrawTool(Tool t)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            bool playing = Application.isPlaying;
            bool enabled = !t.info.PlayOnly || playing;
            string label = t.info.Label;
            if (t.checkedGetter != null)
            {
                bool on = false;
                try { on = (bool)t.checkedGetter.Invoke(null, null); } catch (Exception) { }
                label = (on ? "✔ " : "　 ") + label;
            }
            using (new EditorGUI.DisabledScope(!enabled))
                if (GUILayout.Button(label, GUILayout.Width(190f), GUILayout.Height(24f)))
                {
                    MethodInfo m = t.method;
                    EditorApplication.delayCall += () => Run(m);
                }
            string desc = t.info.Description ?? "";
            if (t.info.PlayOnly && !playing) desc = "（再生中だけ）" + desc;
            GUILayout.Label(desc, descStyle, GUILayout.MinHeight(24f));
        }
    }

    void Run(MethodInfo m)
    {
        try { m.Invoke(null, null); }
        catch (TargetInvocationException e) { Debug.LogException(e.InnerException ?? e); }
        Repaint();
    }
}

public class DekoSceneToolWindow : DekoToolWindow
{
    protected override DekoToolKind Kind { get { return DekoToolKind.Scene; } }

    [MenuItem("デコトラ・レジェンド/シーンツール", false, 1)]
    static void OpenWindow() { Open<DekoSceneToolWindow>("シーンツール"); }
}

public class DekoDataToolWindow : DekoToolWindow
{
    protected override DekoToolKind Kind { get { return DekoToolKind.Data; } }

    [MenuItem("デコトラ・レジェンド/データツール", false, 2)]
    static void OpenWindow() { Open<DekoDataToolWindow>("データツール"); }
}

public class DekoAssetToolWindow : DekoToolWindow
{
    protected override DekoToolKind Kind { get { return DekoToolKind.Asset; } }

    [MenuItem("デコトラ・レジェンド/素材ツール", false, 3)]
    static void OpenWindow() { Open<DekoAssetToolWindow>("素材ツール"); }
}

public class DekoDebugToolWindow : DekoToolWindow
{
    protected override DekoToolKind Kind { get { return DekoToolKind.Debug; } }

    [MenuItem("デコトラ・レジェンド/確認ツール", false, 20)]
    static void OpenWindow() { Open<DekoDebugToolWindow>("確認ツール"); }
}
