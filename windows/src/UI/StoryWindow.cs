using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace AZItqan
{
    /// <summary>«شارك ستوري» (StoryShareView in StoryShare.swift): a preview of the card, the choices, and save / copy.
    /// Instagram and WhatsApp only take a story from the phone app, so the card is saved or copied and sent to the phone.</summary>
    public sealed class StoryWindow : Window
    {
        readonly PrayerEngine engine; StoryItem item; StoryItem.Kind? only; StoryNotchLabel label = StoryNotch.Saved;
        Border previewHost = new Border(); TextBlock status = new TextBlock();

        public StoryWindow(PrayerEngine e)
        {
            engine = e;
            Title = L.tr("شارك ستوري") + " — AZ Itqan"; Width = 700; Height = 560; ResizeMode = ResizeMode.CanMinimize; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            MaxHeight = SystemParameters.WorkArea.Height - 8; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
            SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
            item = StoryPool.Pick(null, engine); RefreshLabel();
            Build();
        }

        public void ShowStory(StoryItem start = null)
        {
            Background = AZ.DeepGradient; Foreground = Ink.Text;
            if (start != null) { item = start; only = null; RefreshLabel(); } else { item = StoryPool.Pick(only, engine); RefreshLabel(); }
            Build();
            if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Topmost = true; Topmost = false;
        }

        void RefreshLabel() { item.Notch = StoryNotch.Text(label, item, engine); }
        void Shuffle() { item = StoryPool.Pick(only, engine); RefreshLabel(); Preview(); }

        void Preview()
        {
            var card = StoryCardView.Build(item);
            var box = new Viewbox { Width = 270, Height = 480, Stretch = Stretch.Uniform, Child = card };
            previewHost.Child = box;
        }

        void Build()
        {
            // a fresh set of elements each time the window is (re)built: one element can only live in one place
            previewHost = new Border(); status = new TextBlock();
            var root = new Grid { Margin = new Thickness(22) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) }); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });

            previewHost.CornerRadius = new CornerRadius(UI.R); previewHost.ClipToBounds = true; previewHost.VerticalAlignment = VerticalAlignment.Top; previewHost.Width = 270; previewHost.Height = 480;
            previewHost.BorderBrush = Ink.Wash(0.12); previewHost.BorderThickness = new Thickness(1);
            previewHost.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 8, Opacity = 0.4, Direction = 270 };
            Preview(); root.Children.Add(previewHost);

            var side = new StackPanel(); Grid.SetColumn(side, 2);
            side.Children.Add(UI.Text(L.tr("شارك ستوري"), 19, Ink.Text, true));
            var sub = UI.Text(L.tr("كل مرة بيطلع كارت جديد… ذِكر أو دعاء أو آية أو حديث"), 11.5, Ink.Muted); sub.Margin = new Thickness(0, 6, 0, 14); side.Children.Add(sub);

            side.Children.Add(Cap(L.tr("النوع")));
            var kinds = StoryPool.Kinds; var names = new List<string> { L.tr("متنوّع") }; names.AddRange(kinds.Select(k => new StoryItem { K = k }.Title));
            int sel = only.HasValue ? kinds.IndexOf(only.Value) + 1 : 0;
            side.Children.Add(SettingsWindow.Segmented(names.ToArray(), sel, i => { only = i == 0 ? (StoryItem.Kind?)null : kinds[i - 1]; Shuffle(); }));

            side.Children.Add(Cap(L.tr("المكتوب في النوتش")));
            var labels = Enum.GetValues(typeof(StoryNotchLabel)).Cast<StoryNotchLabel>().ToList();
            side.Children.Add(SettingsWindow.Segmented(labels.Select(StoryNotch.Title).ToArray(), labels.IndexOf(label), i => { label = labels[i]; StoryNotch.Saved = label; RefreshLabel(); Preview(); }));

            var change = UI.Round(new Border { Padding = new Thickness(0, 8, 0, 9), Background = Ink.Wash(0.08), Cursor = Cursors.Hand, Margin = new Thickness(0, 14, 0, 0),
                Child = new TextBlock { Text = "⟳  " + L.tr("غيّر الكارت"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ink.Text, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = AZ.Emoji } });
            change.MouseLeftButtonUp += (s, e) => Shuffle();
            side.Children.Add(change);
            side.Children.Add(new Border { Height = 1, Background = Ink.Line, Margin = new Thickness(0, 14, 0, 14) });

            var actions = new UniformGrid { Rows = 1 };
            var save = ActionButton(L.tr("حفظ"), "⬇"); save.MouseLeftButtonUp += (s, e) => Save();
            var copy = ActionButton(L.tr("نسخ"), "⧉"); copy.MouseLeftButtonUp += (s, e) => Copy();
            save.Margin = new Thickness(0, 0, 4, 0); copy.Margin = new Thickness(4, 0, 0, 0);
            actions.Children.Add(save); actions.Children.Add(copy);
            side.Children.Add(actions);
            var hint = UI.Text(L.tr("احفظها أو انسخها… وابعتها لموبايلك عشان تنزّلها ستوري أو حالة"), 11, Ink.Muted); hint.Margin = new Thickness(0, 8, 0, 0); side.Children.Add(hint);
            status.FontSize = 11.5; status.Foreground = Ink.Accent; status.TextWrapping = TextWrapping.Wrap; status.FontFamily = AZ.Ui; status.Margin = new Thickness(0, 8, 0, 0);
            side.Children.Add(status);
            root.Children.Add(side);
            Content = root;
        }

        static TextBlock Cap(string s) { var t = UI.Semi(s, 11, Ink.Muted); t.Margin = new Thickness(0, 4, 0, 6); return t; }

        static Border ActionButton(string label, string glyph)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(new TextBlock { Text = glyph, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink.OnAccent, Margin = new Thickness(0, 0, 6, 0), FontFamily = AZ.Emoji });
            row.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink.OnAccent, FontFamily = AZ.Ui });
            return UI.Round(new Border { Child = row, Padding = new Thickness(0, 8, 0, 9), Background = Ink.AccentGradient, Cursor = Cursors.Hand });
        }

        void Save()
        {
            var img = StoryCardView.Render(item); var path = StoryCardView.Save(img, false);
            status.Text = path != null ? L.tr("اتحفظت في Downloads") : L.tr("ماقدرتش أحفظ الصورة");
        }
        void Copy()
        {
            var img = StoryCardView.Render(item);
            status.Text = StoryCardView.Copy(img) ? L.tr("اتنسخت… الزقها في أي حتة (Ctrl+V)") : L.tr("ماقدرتش أنسخ الصورة");
        }
    }
}
