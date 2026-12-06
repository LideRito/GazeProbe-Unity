using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GazeProbe
{
    public sealed class GazeProbeWindow : EditorWindow
    {
        // Half the C++ build's 1024: a quarter of the pixels, so the editor stays responsive.
        private const int LONG_EDGE = 512;

        // Frames are rendered at twice the analysis size and shrunk, which smooths the jagged edges of a render without MSAA.
        private const int CAMERA_LONG_EDGE = 2 * LONG_EDGE;
        private const float PANEL_WIDTH = 330f;
        private const float LABEL_WIDTH = 90f;

        // The view list: the picture under the heat map, the heat map alone, then one entry per channel map.
        private const int OVERLAY_VIEW = 0;
        private const int TOTAL_VIEW = 1;
        private const int FIRST_CHANNEL_VIEW = 2;

        private static readonly Color MARK = new Color(0f, 1f, 0.53f);
        private static readonly Color FACE_MARK = new Color(0.3f, 0.8f, 1f);

        // Settings survive a script reload; the analysis does not, so it has to be run again.
        [SerializeField] private Camera _camera;
        [SerializeField] private Texture2D _texture;
        [SerializeField] private string _filePath = "";
        [SerializeField] private string _analysedName = "";
        [SerializeField] private float[] _weights;
        [SerializeField] private int _view = OVERLAY_VIEW;
        [SerializeField] private float _opacity = (float)Heatmap.OPACITY;
        [SerializeField] private bool _showRegion = true;
        [SerializeField] private bool _showFixation = true;
        [SerializeField] private bool _showFaces = true;
        [SerializeField] private Vector2 _scroll;

        [NonSerialized] private SaliencyModel _model;
        [NonSerialized] private MyPlane _pictureR, _pictureG, _pictureB;
        [NonSerialized] private FaceRegion[] _faces = new FaceRegion[0];
        [NonSerialized] private bool _fromCamera;
        [NonSerialized] private MyPlane _shownR, _shownG, _shownB;
        [NonSerialized] private Color32[] _pixels;
        [NonSerialized] private Texture2D _display;
        [NonSerialized] private string _error;
        [NonSerialized] private bool _analyseRequested;
        [NonSerialized] private double _loadMs, _oklabMs, _saliencyMs, _recombineMs, _redrawMs;
        [NonSerialized] private string[] _viewNames;

        [MenuItem("Window/GazeProbe")]
        private static void Open()
        {
            GetWindow<GazeProbeWindow>("GazeProbe");
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("GazeProbe");
            minSize = new Vector2(640f, 400f);
            if (_weights == null || _weights.Length != Channels.COUNT)
            {
                var defaults = new SaliencyModel();
                _weights = new float[Channels.COUNT];
                for (int c = 0; c < Channels.COUNT; ++c) _weights[c] = (float)defaults.Weight((Channel)c);
            }
            _viewNames = new string[FIRST_CHANNEL_VIEW + Channels.COUNT];
            _viewNames[OVERLAY_VIEW] = "絵に重ねる";
            _viewNames[TOTAL_VIEW] = "顕著性マップ";
            for (int c = 0; c < Channels.COUNT; ++c) _viewNames[FIRST_CHANNEL_VIEW + c] = LabelsJa.Label((Channel)c);
        }

        // The display texture lives outside the managed heap, so it is freed here rather than left to the GC.
        private void OnDisable()
        {
            if (_display != null) DestroyImmediate(_display);
            _display = null;
        }

        private bool HasSource => _camera != null || _texture != null || _filePath.Length > 0;

        private string SourceName =>
            _camera != null ? _camera.name : _texture != null ? _texture.name : Path.GetFileName(_filePath);

        private void RequestAnalysis()
        {
            _analyseRequested = true;
            Repaint();
        }

        private void UseCamera(Camera camera)
        {
            _camera = camera;
            _texture = null;
            _filePath = "";
            RequestAnalysis();
        }

        private void UseTexture(Texture2D texture)
        {
            _camera = null;
            _texture = texture;
            _filePath = "";
            RequestAnalysis();
        }

        private void UseFile(string path)
        {
            _camera = null;
            _texture = null;
            _filePath = path;
            RequestAnalysis();
        }

        // The frame takes the camera's own aspect, which is also what WorldToViewportPoint projects with.
        private static void CameraSize(float aspect, out int width, out int height)
        {
            if (aspect >= 1f)
            {
                width = CAMERA_LONG_EDGE;
                height = Math.Max(1, PixelUtils.RoundHalfEven(CAMERA_LONG_EDGE / aspect));
            }
            else
            {
                height = CAMERA_LONG_EDGE;
                width = Math.Max(1, PixelUtils.RoundHalfEven(CAMERA_LONG_EDGE * aspect));
            }
        }

        private static bool IsPicture(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg";
        }

        private static double Lap(Stopwatch clock)
        {
            double ms = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            return ms;
        }

        private void OnGUI()
        {
            // Work that changes what is drawn runs before layout, so every event of this frame sees the same controls.
            if (_analyseRequested && Event.current.type == EventType.Layout)
            {
                _analyseRequested = false;
                Analyse();
            }

            EditorGUILayout.BeginHorizontal();
            Rect area = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none,
                                                 GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawImage(area);
            EditorGUILayout.BeginVertical(GUILayout.Width(PANEL_WIDTH));
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = LABEL_WIDTH;
            DrawPanel();
            EditorGUIUtility.labelWidth = labelWidth;
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        private void Analyse()
        {
            if (!HasSource) return;
            var clock = Stopwatch.StartNew();
            try
            {
                EditorUtility.DisplayProgressBar("GazeProbe", "読み込み中…", 0.0f);
                int width, height;
                Color32[] pixels;
                bool fromCamera = _camera != null;
                if (fromCamera)
                {
                    CameraSize(_camera.aspect, out width, out height);
                    pixels = ImageCapture.FromCamera(_camera, width, height);
                }
                else if (_texture != null)
                {
                    pixels = ImageCapture.FromTexture(_texture, out width, out height);
                }
                else
                {
                    pixels = ImageCapture.FromFile(_filePath, out width, out height);
                }
                // A camera's background can have zero alpha, so its frames are read as opaque rather than flattened.
                TextureConvert.ToPlanes(pixels, width, height, fromCamera, out MyPlane r, out MyPlane g, out MyPlane b);
                r = Filters.Shrink(r, LONG_EDGE);
                g = Filters.Shrink(g, LONG_EDGE);
                b = Filters.Shrink(b, LONG_EDGE);
                FaceRegion[] faces = fromCamera
                    ? GazeProjection.FromScene(_camera, r.Cols, r.Rows).ToArray()
                    : new FaceRegion[0];
                double loadMs = Lap(clock);

                EditorUtility.DisplayProgressBar("GazeProbe", "Oklab 変換中…", 0.2f);
                PreparedImage img = Oklab.Convert(r, g, b);
                double oklabMs = Lap(clock);

                EditorUtility.DisplayProgressBar("GazeProbe", "チャンネル計算中…", 0.4f);
                var model = new SaliencyModel();
                for (int c = 0; c < Channels.COUNT; ++c) model.SetWeight((Channel)c, _weights[c]);
                model.SetImage(img, faces);

                _model = model;
                _faces = faces;
                _fromCamera = fromCamera;
                _pictureR = r;
                _pictureG = g;
                _pictureB = b;
                _analysedName = SourceName;
                _error = null;
                _loadMs = loadMs;
                _oklabMs = oklabMs;
                _saliencyMs = Lap(clock);
                _recombineMs = 0.0;
                Redraw();
            }
            catch (InvalidDataException e)
            {
                _error = $"画像を読み込めませんでした（{e.Message}）";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _error = $"画像を開けませんでした（{e.Message}）";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private void SetWeight(Channel c, float w)
        {
            _weights[(int)c] = w;
            if (_model == null) return;
            var clock = Stopwatch.StartNew();
            _model.SetWeight(c, w);
            _recombineMs = clock.Elapsed.TotalMilliseconds;
            Redraw();
        }

        // Composited on the CPU into one texture, created once per size and refilled afterwards.
        private void Redraw()
        {
            var clock = Stopwatch.StartNew();
            MyPlane total = _model.Total;
            int rows = total.Rows, cols = total.Cols;
            if (_display == null || _display.width != cols || _display.height != rows)
            {
                if (_display != null) DestroyImmediate(_display);
                _display = new Texture2D(cols, rows, TextureFormat.RGBA32, false, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                };
                _pixels = new Color32[rows * cols];
                _shownR = new MyPlane(rows, cols);
                _shownG = new MyPlane(rows, cols);
                _shownB = new MyPlane(rows, cols);
            }

            if (_view >= FIRST_CHANNEL_VIEW)
                Heatmap.Grey(_model.ChannelMap((Channel)(_view - FIRST_CHANNEL_VIEW)), _shownR, _shownG, _shownB);
            else
                Heatmap.Blend(total, _pictureR, _pictureG, _pictureB, _view == OVERLAY_VIEW ? _opacity : 1.0,
                              _shownR, _shownG, _shownB);
            if (_showRegion)
            {
                bool[] edge = Heatmap.Widen(Heatmap.RegionEdge(_model.Top, rows, cols), rows, cols);
                Heatmap.Paint(edge, MARK.r, MARK.g, MARK.b, _shownR, _shownG, _shownB);
            }
            TextureConvert.ToPixels(_shownR, _shownG, _shownB, _pixels);
            _display.SetPixels32(_pixels);
            _display.Apply(false);
            _redrawMs = clock.Elapsed.TotalMilliseconds;
            Repaint();
        }

        // Fits the picture into the area, centred and keeping its shape; the marks are placed with the same rectangle.
        private static Rect Fit(Rect area, int cols, int rows)
        {
            float scale = Mathf.Min(area.width / cols, area.height / rows);
            float w = cols * scale, h = rows * scale;
            return new Rect(area.x + (area.width - w) / 2f, area.y + (area.height - h) / 2f, w, h);
        }

        private static void Outline(Rect box, Color colour, float thickness)
        {
            EditorGUI.DrawRect(new Rect(box.x, box.y, box.width, thickness), colour);
            EditorGUI.DrawRect(new Rect(box.x, box.yMax - thickness, box.width, thickness), colour);
            EditorGUI.DrawRect(new Rect(box.x, box.y, thickness, box.height), colour);
            EditorGUI.DrawRect(new Rect(box.xMax - thickness, box.y, thickness, box.height), colour);
        }

        private void HandleDrop(Rect area)
        {
            Event e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !area.Contains(e.mousePosition))
                return;
            Texture2D texture = null;
            string path = null;
            foreach (UnityEngine.Object o in DragAndDrop.objectReferences)
            {
                if (o is Texture2D t)
                {
                    texture = t;
                    break;
                }
            }
            if (texture == null)
            {
                foreach (string p in DragAndDrop.paths)
                {
                    if (IsPicture(p))
                    {
                        path = p;
                        break;
                    }
                }
            }
            if (texture == null && path == null) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                if (texture != null) UseTexture(texture);
                else UseFile(path);
            }
            e.Use();
        }

        private void DrawImage(Rect area)
        {
            HandleDrop(area);
            // Layout events hand out placeholder rectangles, so the picture is drawn on repaint only.
            if (Event.current.type != EventType.Repaint) return;
            if (_model == null || _display == null)
            {
                string hint = _analysedName.Length > 0
                    ? "スクリプトが再読み込みされたため、結果が消えました。再解析してください。"
                    : "テクスチャか画像ファイルをここにドロップするか、右の欄から選んでください。";
                GUI.Label(area, hint, EditorStyles.centeredGreyMiniLabel);
                return;
            }

            int rows = _display.height, cols = _display.width;
            Rect fit = Fit(area, cols, rows);
            GUI.DrawTexture(fit, _display, ScaleMode.StretchToFill, false);
            float sx = fit.width / cols, sy = fit.height / rows;
            if (_showFaces)
            {
                foreach (FaceRegion f in _faces)
                {
                    var box = new Rect(fit.x + (float)(f.CentreX - f.SigmaX) * sx, fit.y + (float)(f.CentreY - f.SigmaY) * sy,
                                       (float)(2.0 * f.SigmaX) * sx, (float)(2.0 * f.SigmaY) * sy);
                    Outline(box, FACE_MARK, 2f);
                }
            }
            if (_showFixation)
            {
                // The fixation is already measured from the top left, like GUI coordinates, so no flip here.
                float x = fit.x + (float)_model.Fixation.X * fit.width;
                float y = fit.y + (float)_model.Fixation.Y * fit.height;
                float arm = EditorGUIUtility.singleLineHeight;
                EditorGUI.DrawRect(new Rect(x - arm, y - 1.5f, 2f * arm, 3f), MARK);
                EditorGUI.DrawRect(new Rect(x - 1.5f, y - arm, 3f, 2f * arm), MARK);
            }
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private void DrawPanel()
        {
            Section("入力");
            EditorGUI.BeginChangeCheck();
            var camera = (Camera)EditorGUILayout.ObjectField("カメラ", _camera, typeof(Camera), true);
            if (EditorGUI.EndChangeCheck())
            {
                if (camera != null) UseCamera(camera);
                else _camera = null;
            }
            EditorGUI.BeginChangeCheck();
            var texture = (Texture2D)EditorGUILayout.ObjectField("テクスチャ", _texture, typeof(Texture2D), false);
            if (EditorGUI.EndChangeCheck())
            {
                if (texture != null) UseTexture(texture);
                else _texture = null;
            }
            if (GUILayout.Button("画像ファイルを開く…"))
            {
                string path = EditorUtility.OpenFilePanel("画像を開く", "", "png,jpg,jpeg");
                if (path.Length > 0) UseFile(path);
                // A modal dialog breaks the layout of the event it was opened in, so this event stops here.
                GUIUtility.ExitGUI();
            }
            // Always drawn, even empty: a control that appears halfway through an event breaks the layout.
            EditorGUILayout.LabelField(HasSource ? SourceName : "—", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(!HasSource))
            {
                if (GUILayout.Button("解析")) RequestAnalysis();
            }
            if (_error != null) EditorGUILayout.HelpBox(_error, MessageType.Error);

            Section("重み");
            EditorGUILayout.LabelField("0 にすると、そのチャンネルは完全に切れます。", EditorStyles.miniLabel);
            for (int c = 0; c < Channels.COUNT; ++c)
            {
                var channel = (Channel)c;
                EditorGUI.BeginChangeCheck();
                float w = EditorGUILayout.Slider(new GUIContent(LabelsJa.Label(channel), LabelsJa.Hint(channel)),
                                                 _weights[c], 0f, 2f);
                if (EditorGUI.EndChangeCheck()) SetWeight(channel, w);
            }
            if (GUILayout.Button("初期値に戻す"))
            {
                var defaults = new SaliencyModel();
                for (int c = 0; c < Channels.COUNT; ++c) SetWeight((Channel)c, (float)defaults.Weight((Channel)c));
            }

            Section("表示");
            EditorGUI.BeginChangeCheck();
            _view = EditorGUILayout.Popup("画像", _view, _viewNames);
            // Disabled rather than hidden, so the set of controls never changes between events.
            using (new EditorGUI.DisabledScope(_view != OVERLAY_VIEW))
            {
                _opacity = EditorGUILayout.Slider("不透明度", _opacity, 0f, 1f);
            }
            EditorGUILayout.BeginHorizontal();
            _showRegion = EditorGUILayout.ToggleLeft(
                new GUIContent("上位領域", "顕著性がピークの 90% 以上になる範囲。注視点は、この中で最も強い塊の重心です。"),
                _showRegion, GUILayout.Width(90f));
            if (EditorGUI.EndChangeCheck() && _model != null) Redraw();
            _showFixation = EditorGUILayout.ToggleLeft("注視点", _showFixation, GUILayout.Width(80f));
            _showFaces = EditorGUILayout.ToggleLeft("顔", _showFaces, GUILayout.Width(60f));
            EditorGUILayout.EndHorizontal();

            if (_model == null) return;
            int rows = _model.Total.Rows, cols = _model.Total.Cols;
            FixationPoint fix = _model.Fixation;

            Section("予測注視点");
            EditorGUILayout.LabelField($"x {fix.X:F3}  y {fix.Y:F3}（ピクセル {(int)(fix.X * cols)}, {(int)(fix.Y * rows)}）");

            Section("目を引く要因の内訳");
            Rect header = EditorGUILayout.GetControlRect();
            float bar = (header.width - LABEL_WIDTH) / 2f;
            EditorGUI.LabelField(new Rect(header.x, header.y, LABEL_WIDTH, header.height), "チャンネル", EditorStyles.miniLabel);
            EditorGUI.LabelField(new Rect(header.x + LABEL_WIDTH, header.y, bar, header.height), "画面全体", EditorStyles.miniLabel);
            EditorGUI.LabelField(new Rect(header.x + LABEL_WIDTH + bar, header.y, bar, header.height), "上位領域", EditorStyles.miniLabel);
            for (int c = 0; c < Channels.COUNT; ++c)
            {
                var channel = (Channel)c;
                Rect row = EditorGUILayout.GetControlRect();
                double whole = _model.Share(channel), top = _model.TopShare(channel);
                EditorGUI.LabelField(new Rect(row.x, row.y, LABEL_WIDTH, row.height),
                                     new GUIContent(LabelsJa.Label(channel), LabelsJa.Hint(channel)));
                EditorGUI.ProgressBar(new Rect(row.x + LABEL_WIDTH, row.y, bar - 2f, row.height), (float)whole,
                                      $"{100.0 * whole:F1}%");
                EditorGUI.ProgressBar(new Rect(row.x + LABEL_WIDTH + bar, row.y, bar - 2f, row.height), (float)top,
                                      $"{100.0 * top:F1}%");
            }

            Section("顔（GazeSource）");
            string faceText = !_fromCamera ? "カメラ入力のときだけ、シーンの GazeSource から求めます"
                : _faces.Length == 0 ? "この画面には見つかりませんでした"
                : $"{_faces.Length} 件";
            EditorGUILayout.LabelField(faceText, EditorStyles.wordWrappedLabel);

            Section("処理時間");
            EditorGUILayout.LabelField($"{_analysedName}（解析サイズ {cols} × {rows}）", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"読み込み {_loadMs:F0} ms　Oklab 変換 {_oklabMs:F0} ms");
            EditorGUILayout.LabelField($"チャンネル計算 {_saliencyMs:F0} ms");
            EditorGUILayout.LabelField($"再合成 {_recombineMs:F1} ms　表示の更新 {_redrawMs:F1} ms");
        }
    }
}
