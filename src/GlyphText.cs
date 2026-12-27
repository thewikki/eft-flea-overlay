using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TarkovOverlay
{
    // The text of a button. Signs such as × ▾ ☐ are drawn as lines of one weight instead of letters, which look
    // different in every font.
    internal sealed class GlyphText : StackPanel
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register("Text", typeof(object), typeof(GlyphText),
            new PropertyMetadata(null, delegate(DependencyObject d, DependencyPropertyChangedEventArgs e) { ((GlyphText)d).Build(e.NewValue); }));

        private const double Box = 16.0;

        // Drawn in a square of 16 by 16. "f" = filled
        private static readonly Dictionary<char, KeyValuePair<Geometry, bool>> Shapes = new Dictionary<char, KeyValuePair<Geometry, bool>>
        {
            { '×', Shape("M4,4 L12,12 M12,4 L4,12", false) },
            { '–', Shape("M4,8 L12,8", false) },
            { '−', Shape("M4,8 L12,8", false) },
            { '+', Shape("M8,3.5 L8,12.5 M3.5,8 L12.5,8", false) },
            { '⌃', Shape("M3.5,10.5 L8,6 L12.5,10.5", false) },
            { '⌄', Shape("M3.5,6 L8,10.5 L12.5,6", false) },
            { '▾', Shape("M4.5,6.5 L8,10 L11.5,6.5", false) },
            { '▸', Shape("M6.5,4.5 L10,8 L6.5,11.5", false) },
            { '●', Shape("M8,4.5 A3.5,3.5 0 1 1 7.99,4.5 Z", true) },
            { '○', Shape("M8,2.5 A5.5,5.5 0 1 1 7.99,2.5 Z", false) },
            { '◐', Shape("M8,2.5 A5.5,5.5 0 1 1 7.99,2.5 Z M8,2.5 A5.5,5.5 0 1 1 7.99,2.5 Z M8,2.5 A5.5,5.5 0 0 1 8,13.5 Z", true) }, // Twice the circle, so that only half of it is filled
            { '✓', Shape("M8,2.5 A5.5,5.5 0 1 1 7.99,2.5 Z M5.4,8.2 L7.3,10.1 L10.7,6.3", false) },
            { '☐', Shape("M4.5,2.5 L11.5,2.5 A2,2 0 0 1 13.5,4.5 L13.5,11.5 A2,2 0 0 1 11.5,13.5 L4.5,13.5 A2,2 0 0 1 2.5,11.5 L2.5,4.5 A2,2 0 0 1 4.5,2.5 Z", false) },
            { '☑', Shape("M4.5,2.5 L11.5,2.5 A2,2 0 0 1 13.5,4.5 L13.5,11.5 A2,2 0 0 1 11.5,13.5 L4.5,13.5 A2,2 0 0 1 2.5,11.5 L2.5,4.5 A2,2 0 0 1 4.5,2.5 Z M5.2,8.2 L7.2,10.2 L10.9,6", false) },
            { '☆', Shape(Star, false) },
            { '★', Shape(Star, true) }
        };
        private const string Star = "M8,2 L9.8,5.9 L14,6.4 L10.9,9.3 L11.7,13.5 L8,11.4 L4.3,13.5 L5.1,9.3 L2,6.4 L6.2,5.9 Z";

        public GlyphText()
        {
            Orientation = Orientation.Horizontal;
        }

        public object Text
        {
            get { return GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        // The font size of the button arrives after its text
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property != TextElement.FontSizeProperty) return;
            foreach (UIElement child in Children)
            {
                Viewbox sign = child as Viewbox;
                if (sign != null) sign.Width = sign.Height = SignSize();
            }
        }

        private double SignSize()
        {
            return Math.Round(TextElement.GetFontSize(this) * 1.15);
        }

        private static KeyValuePair<Geometry, bool> Shape(string path, bool filled)
        {
            Geometry g = Geometry.Parse(path);
            g.Freeze();
            return new KeyValuePair<Geometry, bool>(g, filled);
        }

        private void Build(object value)
        {
            Children.Clear();
            string text = value as string;
            if (string.IsNullOrEmpty(text)) return;
            char first = text[0], last = text[text.Length - 1];
            if (Shapes.ContainsKey(first) && (text.Length == 1 || text[1] == ' '))
            {
                AddShape(first, text.Length > 1 ? 4 : 0, 0);
                text = text.Substring(Math.Min(text.Length, 2));
            }
            else if (Shapes.ContainsKey(last) && text.Length > 2 && text[text.Length - 2] == ' ')
            {
                AddText(text.Substring(0, text.Length - 2));
                AddShape(last, 0, 3);
                return;
            }
            if (text.Length > 0) AddText(text);
        }

        private void AddText(string text)
        {
            Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        }

        private void AddShape(char sign, double right, double left)
        {
            KeyValuePair<Geometry, bool> shape = Shapes[sign];
            Path p = new Path
            {
                Data = shape.Key,
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = Box,
                Height = Box
            };
            Binding color = new Binding { Path = new PropertyPath(TextElement.ForegroundProperty), RelativeSource = new RelativeSource(RelativeSourceMode.Self) };
            p.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, color);
            if (shape.Value) p.SetBinding(System.Windows.Shapes.Shape.FillProperty, color);
            Children.Add(new Viewbox { Width = SignSize(), Height = SignSize(), Child = p, Margin = new Thickness(left, 0, right, 0), VerticalAlignment = VerticalAlignment.Center });
        }

    }
}
