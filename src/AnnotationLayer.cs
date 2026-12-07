using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MiniSnip
{
    internal enum AnnotationTool
    {
        Rectangle,
        Ellipse,
        Pen
    }

    internal sealed class AnnotationLayer
    {
        private readonly List<Stroke> _strokes = new List<Stroke>();
        private Stroke _activeStroke;

        internal bool IsDrawing
        {
            get { return _activeStroke != null; }
        }

        internal bool CanUndo
        {
            get { return _strokes.Count > 0; }
        }

        internal void Begin(AnnotationTool tool, Color color, Point start)
        {
            _activeStroke = new Stroke(tool, color, start);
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
                _strokes.Add(_activeStroke);
            }

            _activeStroke = null;
        }

        internal void Cancel()
        {
            _activeStroke = null;
        }

        internal void Undo()
        {
            if (CanUndo)
            {
                _strokes.RemoveAt(_strokes.Count - 1);
            }
        }

        internal void Draw(Graphics graphics)
        {
            if (!CanUndo && !IsDrawing)
            {
                return;
            }

            SmoothingMode previousMode = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                foreach (Stroke stroke in _strokes)
                {
                    stroke.Draw(graphics);
                }

                if (IsDrawing)
                {
                    _activeStroke.Draw(graphics);
                }
            }
            finally
            {
                graphics.SmoothingMode = previousMode;
            }
        }

        private sealed class Stroke
        {
            private const float StrokeWidth = 3f;
            private readonly AnnotationTool _tool;
            private readonly Color _color;
            private readonly Point _start;
            private readonly List<Point> _penPoints;
            private Point _current;

            internal Stroke(AnnotationTool tool, Color color, Point start)
            {
                _tool = tool;
                _color = color;
                _start = start;
                _current = start;
                if (tool == AnnotationTool.Pen)
                {
                    _penPoints = new List<Point> { start };
                }
            }

            internal bool HasInk
            {
                get { return _penPoints != null || (_start.X != _current.X && _start.Y != _current.Y); }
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
                    if (_penPoints != null)
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        graphics.DrawLines(pen, _penPoints.ToArray());
                    }
                    else
                    {
                        Rectangle bounds = SelectionGeometry.Normalize(_start, _current);
                        if (_tool == AnnotationTool.Rectangle)
                        {
                            graphics.DrawRectangle(pen, bounds);
                        }
                        else
                        {
                            graphics.DrawEllipse(pen, bounds);
                        }
                    }
                }
            }
        }
    }
}
