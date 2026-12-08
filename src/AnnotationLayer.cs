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

        internal bool TryBeginMove(Point point)
        {
            if (_marks.Count == 0)
            {
                return false;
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
                                _movingMark = mark;
                                _grabPoint = point;
                                _originalOffset = mark.Offset;
                                return true;
                            }
                        }
                    }
                }
            }
            return false;
        }

        internal void MoveTo(Point point)
        {
            _movingMark.Offset = new Point(_originalOffset.X + point.X - _grabPoint.X,
                _originalOffset.Y + point.Y - _grabPoint.Y);
        }

        internal void EndMove(Point point)
        {
            MoveTo(point);
            Mark mark = _movingMark;
            Point previous = _originalOffset;
            if (mark.Offset != previous)
            {
                _undo.Push(delegate { mark.Offset = previous; });
            }
            _movingMark = null;
        }

        private void AddMark(Action<Graphics> draw)
        {
            _marks.Add(new Mark(draw));
            _undo.Push(delegate { _marks.RemoveAt(_marks.Count - 1); });
        }

        internal static Font CreateTextFont()
        {
            return new Font(SystemFonts.MessageBoxFont.FontFamily, 19f, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        internal void Begin(AnnotationTool tool, Color color, Point start)
        {
            _pendingCurve = null;
            _activeStroke = tool == AnnotationTool.Text ? null : new Stroke(tool, color, start);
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
                    AddMark(_activeStroke.Draw);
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
                AddMark(_pendingCurve.Draw);
                _pendingCurve = null;
            }
        }

        internal void AddText(Color color, Rectangle bounds, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            AddMark(delegate(Graphics graphics)
            {
                using (Font font = CreateTextFont())
                using (SolidBrush brush = new SolidBrush(color))
                {
                    graphics.DrawString(text, font, brush, bounds);
                }
            });
        }

        internal void Cancel()
        {
            if (_movingMark != null)
            {
                _movingMark.Offset = _originalOffset;
                _movingMark = null;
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
                    mark.Draw(graphics);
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

        private sealed class Mark
        {
            private readonly Action<Graphics> _draw;
            internal Point Offset { get; set; }

            internal Mark(Action<Graphics> draw)
            {
                _draw = draw;
            }

            internal void Draw(Graphics graphics)
            {
                if (Offset.IsEmpty)
                {
                    _draw(graphics);
                    return;
                }
                GraphicsState saved = graphics.Save();
                try
                {
                    graphics.TranslateTransform(Offset.X, Offset.Y);
                    _draw(graphics);
                }
                finally
                {
                    graphics.Restore(saved);
                }
            }
        }

        private sealed class Stroke
        {
            private const float StrokeWidth = 3f;
            private readonly Color _color;
            private readonly Point _start;
            private readonly List<Point> _penPoints;
            private Point _current;

            internal Stroke(AnnotationTool tool, Color color, Point start)
            {
                Tool = tool;
                _color = color;
                _start = start;
                _current = start;
                if (tool == AnnotationTool.Pen)
                {
                    _penPoints = new List<Point> { start };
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
                        float radius = StrokeWidth / 2f;
                        graphics.FillEllipse(brush, _start.X - radius, _start.Y - radius, StrokeWidth, StrokeWidth);
                    }
                    return;
                }

                using (Pen pen = new Pen(_color, StrokeWidth))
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

                // Offset both Bezier control points so that the curve passes through the chosen bend.
                float dx = _current.X - _start.X;
                float dy = _current.Y - _start.Y;
                float offsetX = (Bend.Value.X - (_start.X + dx / 2f)) * (4f / 3f);
                float offsetY = (Bend.Value.Y - (_start.Y + dy / 2f)) * (4f / 3f);
                PointF first = new PointF(_start.X + dx / 3f + offsetX, _start.Y + dy / 3f + offsetY);
                PointF second = new PointF(_current.X - dx / 3f + offsetX, _current.Y - dy / 3f + offsetY);
                graphics.DrawBezier(pen, _start, first, second, _current);
            }
        }
    }
}
