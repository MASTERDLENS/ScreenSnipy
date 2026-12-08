using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MiniSnip
{
    internal enum AnnotationTool
    {
        Rectangle,
        Ellipse,
        Pen,
        Arrow,
        Line,
        Curve,
        Text
    }

    internal sealed class AnnotationLayer
    {
        private readonly List<Mark> _marks = new List<Mark>();
        private readonly Stack<Action> _undo = new Stack<Action>();
        private Mark _movingMark;
        private Mark _selected;
        private Mark _editingText;
        private Point _resizeCorner;
        private bool _rotating;
        private bool _resizing;
        private RectangleF _originalBounds;
        private float _originalAngle;
        private double _startAngle;
        private Point _grabPoint;
        private Point _originalOffset;
        private Stroke _activeStroke;
        private Stroke _pendingCurve;

        internal bool IsDrawing
        {
            get { return _activeStroke != null; }
        }

        internal bool HasPendingCurve
        {
            get { return _pendingCurve != null; }
        }

        internal bool CanUndo
        {
            get { return _undo.Count > 0; }
        }

        internal bool IsMoving
        {
            get { return _movingMark != null; }
        }

        private Mark HitTest(Point point)
        {
            if (_marks.Count == 0)
            {
                return null;
            }

            // Hit-test the same painted pixels used for export, including arrowheads and text.
            const int radius = 6;
            const int size = radius * 2 + 1;
            using (var sample = new Bitmap(size, size))
            using (Graphics graphics = Graphics.FromImage(sample))
            {
                graphics.TranslateTransform(radius - point.X, radius - point.Y);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                for (int index = _marks.Count - 1; index >= 0; index--)
                {
                    Mark mark = _marks[index];
                    RectangleF bounds = mark.DisplayBounds;
                    bounds.Inflate(radius, radius);
                    if (!bounds.Contains(point)) { continue; }
                    if (mark.Text != null)
                    {
                        if (mark.Bounds.Contains(mark.ToLocal(point))) { return mark; }
                        continue;
                    }
                    graphics.Clear(Color.Transparent);
                    mark.Draw(graphics);
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            int dx = x - radius;
                            int dy = y - radius;
                            if (dx * dx + dy * dy <= radius * radius && sample.GetPixel(x, y).A > 32)
                            {
                                return mark;
                            }
                        }
                    }
                }
            }
            return null;
        }

        internal bool CanMoveAt(Point point)
        {
            return HitTest(point) != null;
        }

        internal bool TryBeginMove(Point point)
        {
            _selected = HitTest(point);
            if (_selected == null) { return false; }
            _movingMark = _selected;
            _grabPoint = point;
            _originalOffset = _selected.Offset;
            _originalAngle = _selected.Angle;
            return true;
        }

        internal bool IsRotating { get { return _rotating; } }
        internal bool IsResizing { get { return _resizing; } }
        internal bool HasSelectedText { get { return _selected != null && _selected.Text != null; } }

        internal bool DeleteSelected()
        {
            if (_selected == null || IsMoving || IsDrawing || HasPendingCurve) { return false; }
            Mark mark = _selected;
            int index = _marks.IndexOf(mark);
            _marks.RemoveAt(index);
            _selected = null;
            _undo.Push(delegate { _marks.Insert(index, mark); _selected = mark; });
            return true;
        }

        internal Font SelectedTextFont()
        {
            return HasSelectedText ? _selected.Text.CreateFont() : CreateTextFont();
        }

        internal void SetSelectedTextFont(Font font)
        {
            if (!HasSelectedText) { return; }
            TextMark text = _selected.Text;
            string family = text.Family;
            float size = text.Size;
            FontStyle style = text.Style;
            if (family == font.Name && size == font.SizeInPoints && style == font.Style) { return; }
            text.SetFont(font);
            _undo.Push(delegate { text.Family = family; text.Size = size; text.Style = style; });
        }

        internal void SetSelectedTextColor(Color color)
        {
            if (!HasSelectedText || _selected.Text.Color == color) { return; }
            TextMark text = _selected.Text;
            Color previous = text.Color;
            text.Color = color;
            _undo.Push(delegate { text.Color = previous; });
        }

        private PointF ResizeHandle(Point corner, Rectangle selection)
        {
            RectangleF bounds = _selected.Bounds;
            PointF handle = _selected.ToScreen(TextCorner(bounds, corner));
            return new PointF(Math.Max(selection.Left + 5, Math.Min(selection.Right - 6, handle.X)),
                Math.Max(selection.Top + 5, Math.Min(selection.Bottom - 6, handle.Y)));
        }

        internal static readonly Point[] TextCorners =
        {
            new Point(-1, -1), new Point(1, -1), new Point(-1, 1), new Point(1, 1)
        };

        internal static int TextInset(float width, float height)
        {
            return Math.Min(6, Math.Max(0, ((int)Math.Min(width, height) - 1) / 2));
        }

        internal static PointF TextCorner(RectangleF bounds, Point corner)
        {
            return new PointF(corner.X < 0 ? bounds.Left : bounds.Right, corner.Y < 0 ? bounds.Top : bounds.Bottom);
        }

        internal static bool IsNearHandle(Point point, PointF handle)
        {
            return Math.Abs(point.X - handle.X) <= 5 && Math.Abs(point.Y - handle.Y) <= 5;
        }

        internal Point ResizeCornerAt(Point point, Rectangle selection)
        {
            if (!HasSelectedText || selection.Width < 22 || selection.Height < 22) { return Point.Empty; }
            foreach (Point corner in TextCorners)
            {
                if (IsNearHandle(point, ResizeHandle(corner, selection))) { return corner; }
            }
            return Point.Empty;
        }

        internal bool TryBeginResize(Point point, Rectangle selection)
        {
            _resizeCorner = ResizeCornerAt(point, selection);
            if (_resizeCorner.IsEmpty) { return false; }
            _movingMark = _selected;
            _resizing = true;
            _originalBounds = _selected.Bounds;
            _originalOffset = _selected.Offset;
            _originalAngle = _selected.Angle;
            _grabPoint = point;
            return true;
        }

        private PointF RotationHandle(Rectangle selection)
        {
            RectangleF bounds = _selected.DisplayBounds;
            float x = Math.Max(selection.Left + 9, Math.Min(selection.Right - 9, _selected.Center.X));
            float y = bounds.Top - 22;
            if (y < selection.Top + 9) { y = bounds.Bottom + 22; }
            if (y > selection.Bottom - 9)
            {
                y = selection.Top + 9;
                x = _selected.Center.X <= selection.Left + selection.Width / 2
                    ? selection.Right - 9 : selection.Left + 9;
            }
            return new PointF(x, Math.Max(selection.Top + 9, Math.Min(selection.Bottom - 9, y)));
        }

        internal bool CanRotateAt(Point point, Rectangle selection)
        {
            if (_selected == null || selection.Width < 22 || selection.Height < 22) { return false; }
            PointF handle = RotationHandle(selection);
            float dx = point.X - handle.X;
            float dy = point.Y - handle.Y;
            return dx * dx + dy * dy <= 100;
        }

        internal bool TryBeginRotate(Point point, Rectangle selection)
        {
            if (!CanRotateAt(point, selection)) { return false; }
            _movingMark = _selected;
            _rotating = true;
            _originalOffset = _selected.Offset;
            _originalAngle = _selected.Angle;
            _startAngle = PointerAngle(point, _selected.Center);
            return true;
        }

        private static double PointerAngle(Point point, PointF center)
        {
            return Math.Atan2(point.Y - center.Y, point.X - center.X);
        }

        internal void DrawSelection(Graphics graphics, Rectangle selection)
        {
            if (_selected == null || selection.Width < 22 || selection.Height < 22) { return; }
            PointF handle = RotationHandle(selection);
            RectangleF bounds = _selected.DisplayBounds;
            PointF attachment = new PointF(Math.Max(bounds.Left, Math.Min(bounds.Right, handle.X)),
                Math.Max(bounds.Top, Math.Min(bounds.Bottom, handle.Y)));
            using (var guide = new Pen(Color.DeepSkyBlue))
            using (var ink = new Pen(Color.FromArgb(26, 63, 94), 1.5f))
            {
                guide.DashStyle = DashStyle.Dot;
                graphics.DrawRectangle(guide, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                graphics.DrawLine(guide, attachment, handle);
                graphics.FillEllipse(Brushes.White, handle.X - 9, handle.Y - 9, 18, 18);
                graphics.DrawEllipse(ink, handle.X - 9, handle.Y - 9, 18, 18);
                DrawRotationGlyph(graphics, ink, new PointF(handle.X - 8, handle.Y - 8), 0.5f);
                if (HasSelectedText)
                {
                    foreach (Point corner in TextCorners)
                    {
                        DrawTextGrip(graphics, ink, ResizeHandle(corner, selection));
                    }
                }
            }
        }

        internal static void DrawTextGrip(Graphics graphics, Pen pen, PointF point)
        {
            var grip = new RectangleF(point.X - 3, point.Y - 3, 6, 6);
            graphics.FillRectangle(Brushes.White, grip);
            graphics.DrawRectangle(pen, grip.X, grip.Y, grip.Width, grip.Height);
        }

        internal static void DrawRotationGlyph(Graphics graphics, Pen pen, PointF origin, float scale)
        {
            using (var path = new GraphicsPath())
            using (var transform = new Matrix(scale, 0, 0, scale, origin.X, origin.Y))
            {
                path.AddBezier(6, 23, 5, 10, 11, 5, 25, 8);
                path.AddLine(25, 8, 20, 13);
                path.StartFigure();
                path.AddLine(20, 3, 25, 8);
                path.StartFigure();
                path.AddLines(new[] { new Point(17, 20), new Point(24, 20), new Point(24, 27) });
                path.Transform(transform);
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                graphics.DrawPath(pen, path);
            }
        }

        internal void SetSelectedWidth(float width)
        {
            Stroke stroke = _selected == null ? null : _selected.Stroke;
            if (stroke == null || stroke.Width == width) { return; }
            float previous = stroke.Width;
            stroke.Width = width;
            _undo.Push(delegate { stroke.Width = previous; });
        }

        internal void MoveTo(Point point)
        {
            if (_resizing)
            {
                PointF delta = Mark.Rotate(point.X - _grabPoint.X, point.Y - _grabPoint.Y, -_originalAngle);
                RectangleF bounds = _originalBounds;
                bounds.Width = Math.Max(Math.Min(12, bounds.Width), bounds.Width + _resizeCorner.X * delta.X);
                bounds.Height = Math.Max(Math.Min(12, bounds.Height), bounds.Height + _resizeCorner.Y * delta.Y);
                float dx = _resizeCorner.X * (bounds.Width - _originalBounds.Width) / 2;
                float dy = _resizeCorner.Y * (bounds.Height - _originalBounds.Height) / 2;
                if (_resizeCorner.X < 0) { bounds.X = _originalBounds.Right - bounds.Width; }
                if (_resizeCorner.Y < 0) { bounds.Y = _originalBounds.Bottom - bounds.Height; }
                PointF shift = Mark.Rotate(dx, dy, _originalAngle);
                _movingMark.Bounds = bounds;
                _movingMark.Offset = new Point(_originalOffset.X + (int)Math.Round(shift.X - dx),
                    _originalOffset.Y + (int)Math.Round(shift.Y - dy));
                return;
            }
            if (_rotating)
            {
                PointF center = _movingMark.Center;
                if (Math.Abs(point.X - center.X) + Math.Abs(point.Y - center.Y) >= 2)
                {
                    _movingMark.Angle = (float)((_originalAngle + (PointerAngle(point, center) - _startAngle) * 180 / Math.PI) % 360);
                }
                return;
            }
            _movingMark.Offset = new Point(_originalOffset.X + point.X - _grabPoint.X,
                _originalOffset.Y + point.Y - _grabPoint.Y);
        }

        internal void EndMove(Point point)
        {
            MoveTo(point);
            Mark mark = _movingMark;
            Point previous = _originalOffset;
            float previousAngle = _originalAngle;
            RectangleF previousBounds = _resizing ? _originalBounds : mark.Bounds;
            if (mark.Offset != previous || mark.Angle != previousAngle || mark.Bounds != previousBounds)
            {
                _undo.Push(delegate { mark.Offset = previous; mark.Angle = previousAngle; mark.Bounds = previousBounds; });
            }
            _rotating = _resizing = false;
            _movingMark = null;
        }

        private void AddMark(Action<Graphics> draw, RectangleF bounds, Stroke stroke = null, TextMark text = null)
        {
            var mark = new Mark(draw, bounds, stroke, text);
            _marks.Add(mark);
            _selected = mark;
            _undo.Push(delegate { _marks.Remove(mark); if (_selected == mark) { _selected = null; } });
        }

        internal static Font CreateTextFont()
        {
            return new Font(SystemFonts.MessageBoxFont.FontFamily, 19f, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        internal void Begin(AnnotationTool tool, Color color, Point start, float width = 3f)
        {
            _selected = null;
            _pendingCurve = null;
            _activeStroke = tool == AnnotationTool.Text ? null : new Stroke(tool, color, start, width);
        }

        internal void Extend(Point current)
        {
            if (_activeStroke != null)
            {
                _activeStroke.Extend(current);
            }
        }

        internal void End(Point point)
        {
            if (_activeStroke == null)
            {
                return;
            }

            _activeStroke.Extend(point);
            if (_activeStroke.HasInk)
            {
                if (_activeStroke.Tool == AnnotationTool.Curve)
                {
                    _pendingCurve = _activeStroke;
                }
                else
                {
                    AddMark(_activeStroke.Draw, _activeStroke.Bounds, _activeStroke);
                }
            }

            _activeStroke = null;
        }

        internal void SetCurveBend(Point point)
        {
            if (_pendingCurve != null)
            {
                _pendingCurve.Bend = point;
            }
        }

        internal void CommitCurve(Point point)
        {
            if (_pendingCurve != null)
            {
                _pendingCurve.Bend = point;
                AddMark(_pendingCurve.Draw, _pendingCurve.Bounds, _pendingCurve);
                _pendingCurve = null;
            }
        }

        internal bool TryEditText(Point point, out Rectangle bounds, out string value, out Color color, out Font font)
        {
            Mark mark = HitTest(point);
            if (mark == null || mark.Text == null)
            {
                bounds = Rectangle.Empty;
                value = null;
                color = Color.Empty;
                font = null;
                return false;
            }
            _editingText = _selected = mark;
            bounds = Rectangle.Round(mark.Bounds);
            bounds.Offset(mark.Offset);
            value = mark.Text.Value;
            color = mark.Text.Color;
            font = mark.Text.CreateFont();
            return true;
        }

        internal void CancelTextEdit()
        {
            _editingText = null;
        }

        internal void CommitTextEdit(Color color, Rectangle bounds, string value, Font font)
        {
            Mark mark = _editingText;
            _editingText = null;
            if (mark == null)
            {
                AddText(color, bounds, value, font);
                return;
            }
            if (string.IsNullOrWhiteSpace(value))
            {
                DeleteSelected();
                return;
            }
            RectangleF oldBounds = mark.Bounds;
            Rectangle oldEditorBounds = Rectangle.Round(oldBounds);
            Point oldOffset = mark.Offset;
            oldEditorBounds.Offset(oldOffset);
            TextMark oldText = mark.Text;
            if (bounds == oldEditorBounds && oldText.Value == value && oldText.Color == color &&
                oldText.Family == font.Name && oldText.Size == font.SizeInPoints && oldText.Style == font.Style)
            {
                return;
            }
            var text = new TextMark { Color = color, Value = value };
            text.SetFont(font);
            mark.Text = text;
            mark.Bounds = bounds;
            mark.Offset = Point.Empty;
            _undo.Push(delegate { mark.Text = oldText; mark.Bounds = oldBounds; mark.Offset = oldOffset; });
        }

        internal void AddText(Color color, Rectangle bounds, string text, Font font = null)
        {
            if (string.IsNullOrWhiteSpace(text) || bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            var mark = new TextMark { Value = text, Color = color };
            if (font == null)
            {
                using (Font defaultFont = CreateTextFont()) { mark.SetFont(defaultFont); }
            }
            else
            {
                mark.SetFont(font);
            }
            AddMark(null, bounds, text: mark);
        }

        internal void Cancel()
        {
            if (_movingMark != null)
            {
                _movingMark.Offset = _originalOffset;
                _movingMark.Angle = _originalAngle;
                if (_resizing) { _movingMark.Bounds = _originalBounds; }
                _movingMark = null;
                _rotating = _resizing = false;
            }
            _activeStroke = null;
            _pendingCurve = null;
        }

        internal void Undo()
        {
            if (CanUndo)
            {
                _undo.Pop()();
            }
        }

        internal void Draw(Graphics graphics)
        {
            if (!CanUndo && !IsDrawing && !HasPendingCurve)
            {
                return;
            }

            SmoothingMode previousMode = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                foreach (Mark mark in _marks)
                {
                    if (mark != _editingText) { mark.Draw(graphics); }
                }

                if (_activeStroke != null)
                {
                    _activeStroke.Draw(graphics);
                }

                if (_pendingCurve != null)
                {
                    _pendingCurve.Draw(graphics);
                }
            }
            finally
            {
                graphics.SmoothingMode = previousMode;
            }
        }

        private sealed class TextMark
        {
            internal string Value;
            internal Color Color;
            internal string Family;
            internal float Size;
            internal FontStyle Style;

            internal Font CreateFont()
            {
                return new Font(Family, Size, Style, GraphicsUnit.Point);
            }

            internal void SetFont(Font font)
            {
                Family = font.Name;
                Size = font.SizeInPoints;
                Style = font.Style;
            }
        }

        private sealed class Mark
        {
            private readonly Action<Graphics> _draw;
            internal RectangleF Bounds { get; set; }
            internal TextMark Text { get; set; }
            internal Point Offset { get; set; }
            internal float Angle { get; set; }
            internal Stroke Stroke { get; private set; }

            internal Mark(Action<Graphics> draw, RectangleF bounds, Stroke stroke, TextMark text)
            {
                _draw = draw;
                Bounds = bounds;
                Stroke = stroke;
                Text = text;
            }

            private PointF Pivot
            {
                get { return new PointF(Bounds.Left + Bounds.Width / 2, Bounds.Top + Bounds.Height / 2); }
            }

            internal PointF Center
            {
                get { return new PointF(Pivot.X + Offset.X, Pivot.Y + Offset.Y); }
            }

            internal RectangleF DisplayBounds
            {
                get
                {
                    RectangleF bounds = Bounds;
                    float padding = Stroke == null ? 1 : Stroke.Width *
                        (Stroke.Tool == AnnotationTool.Arrow ? 5 : 0.5f);
                    bounds.Inflate(padding, padding);
                    if (Angle == 0)
                    {
                        bounds.Offset(Offset.X, Offset.Y);
                        return bounds;
                    }
                    double radians = Angle * Math.PI / 180;
                    double cosine = Math.Abs(Math.Cos(radians));
                    double sine = Math.Abs(Math.Sin(radians));
                    float width = (float)(bounds.Width * cosine + bounds.Height * sine);
                    float height = (float)(bounds.Width * sine + bounds.Height * cosine);
                    return new RectangleF(Center.X - width / 2, Center.Y - height / 2, width, height);
                }
            }

            internal PointF ToLocal(Point point)
            {
                PointF delta = Rotate(point.X - Center.X, point.Y - Center.Y, -Angle);
                return new PointF(Pivot.X + delta.X, Pivot.Y + delta.Y);
            }

            internal PointF ToScreen(PointF point)
            {
                PointF delta = Rotate(point.X - Pivot.X, point.Y - Pivot.Y, Angle);
                return new PointF(Center.X + delta.X, Center.Y + delta.Y);
            }

            internal static PointF Rotate(float x, float y, float angle)
            {
                double radians = angle * Math.PI / 180;
                double cos = Math.Cos(radians);
                double sin = Math.Sin(radians);
                return new PointF((float)(x * cos - y * sin), (float)(x * sin + y * cos));
            }

            private void DrawContent(Graphics graphics)
            {
                if (Text == null)
                {
                    _draw(graphics);
                    return;
                }
                using (Font font = Text.CreateFont())
                using (var brush = new SolidBrush(Text.Color))
                {
                    RectangleF content = Bounds;
                    int inset = TextInset(content.Width, content.Height);
                    content.Inflate(-inset, -inset);
                    graphics.DrawString(Text.Value, font, brush, content);
                }
            }

            internal void Draw(Graphics graphics)
            {
                if (Offset.IsEmpty && Angle == 0)
                {
                    DrawContent(graphics);
                    return;
                }
                GraphicsState saved = graphics.Save();
                try
                {
                    graphics.TranslateTransform(Center.X, Center.Y);
                    graphics.RotateTransform(Angle);
                    graphics.TranslateTransform(-Pivot.X, -Pivot.Y);
                    DrawContent(graphics);
                }
                finally
                {
                    graphics.Restore(saved);
                }
            }
        }

        private sealed class Stroke
        {
            internal float Width { get; set; }
            private readonly Color _color;
            private readonly Point _start;
            private readonly List<Point> _penPoints;
            private Point _current;

            internal Stroke(AnnotationTool tool, Color color, Point start, float width)
            {
                Tool = tool;
                Width = width;
                _color = color;
                _start = start;
                _current = start;
                if (tool == AnnotationTool.Pen)
                {
                    _penPoints = new List<Point> { start };
                }
            }

            internal RectangleF Bounds
            {
                get
                {
                    RectangleF bounds = SelectionGeometry.Normalize(_start, _current);
                    if (_penPoints != null)
                    {
                        foreach (Point p in _penPoints)
                        {
                            bounds = RectangleF.FromLTRB(Math.Min(bounds.Left, p.X), Math.Min(bounds.Top, p.Y),
                                Math.Max(bounds.Right, p.X), Math.Max(bounds.Bottom, p.Y));
                        }
                    }
                    if (Tool == AnnotationTool.Curve && Bend.HasValue)
                    {
                        PointF first, second;
                        CurveControls(out first, out second);
                        using (var path = new GraphicsPath())
                        {
                            path.AddBezier(_start, first, second, _current);
                            bounds = path.GetBounds();
                        }
                    }
                    return bounds;
                }
            }

            internal AnnotationTool Tool { get; private set; }
            internal Point? Bend { get; set; }

            internal bool HasInk
            {
                get
                {
                    if (Tool == AnnotationTool.Rectangle || Tool == AnnotationTool.Ellipse)
                    {
                        return _start.X != _current.X && _start.Y != _current.Y;
                    }

                    return _penPoints != null || _start != _current;
                }
            }

            internal void Extend(Point point)
            {
                if (point == _current)
                {
                    return;
                }

                _current = point;
                if (_penPoints != null)
                {
                    _penPoints.Add(point);
                }
            }

            internal void Draw(Graphics graphics)
            {
                if (!HasInk)
                {
                    return;
                }

                if (_penPoints != null && _penPoints.Count == 1)
                {
                    using (SolidBrush brush = new SolidBrush(_color))
                    {
                        float radius = Width / 2f;
                        graphics.FillEllipse(brush, _start.X - radius, _start.Y - radius, Width, Width);
                    }
                    return;
                }

                using (Pen pen = new Pen(_color, Width))
                {
                    switch (Tool)
                    {
                        case AnnotationTool.Pen:
                            pen.StartCap = LineCap.Round;
                            pen.EndCap = LineCap.Round;
                            pen.LineJoin = LineJoin.Round;
                            graphics.DrawLines(pen, _penPoints.ToArray());
                            break;
                        case AnnotationTool.Rectangle:
                            graphics.DrawRectangle(pen, SelectionGeometry.Normalize(_start, _current));
                            break;
                        case AnnotationTool.Ellipse:
                            graphics.DrawEllipse(pen, SelectionGeometry.Normalize(_start, _current));
                            break;
                        case AnnotationTool.Arrow:
                            using (AdjustableArrowCap arrow = new AdjustableArrowCap(4f, 5f))
                            {
                                pen.CustomEndCap = arrow;
                                graphics.DrawLine(pen, _start, _current);
                            }
                            break;
                        case AnnotationTool.Line:
                            graphics.DrawLine(pen, _start, _current);
                            break;
                        case AnnotationTool.Curve:
                            DrawCurve(graphics, pen);
                            break;
                    }
                }
            }

            private void DrawCurve(Graphics graphics, Pen pen)
            {
                if (!Bend.HasValue)
                {
                    graphics.DrawLine(pen, _start, _current);
                    return;
                }

                PointF first, second;
                CurveControls(out first, out second);
                graphics.DrawBezier(pen, _start, first, second, _current);
            }

            private void CurveControls(out PointF first, out PointF second)
            {
                // Offset both Bezier control points so that the curve passes through the chosen bend.
                float dx = _current.X - _start.X;
                float dy = _current.Y - _start.Y;
                float offsetX = (Bend.Value.X - (_start.X + dx / 2f)) * (4f / 3f);
                float offsetY = (Bend.Value.Y - (_start.Y + dy / 2f)) * (4f / 3f);
                first = new PointF(_start.X + dx / 3f + offsetX, _start.Y + dy / 3f + offsetY);
                second = new PointF(_current.X - dx / 3f + offsetX, _current.Y - dy / 3f + offsetY);
            }
        }
    }
}
