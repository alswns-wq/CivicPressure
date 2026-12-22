using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using UnityEngine;

namespace CivicPressure
{
    // Drawing helpers for the folding-inbox screens. Every coordinate and font size is a design pixel at 100%;
    // Scale turns it into a game UI pixel, so the whole interface grows and shrinks together.
    internal static class Paper
    {
        internal static readonly Color32 Ink = new Color32(36, 50, 61, 255), Ink2 = new Color32(86, 101, 111, 255),
            Sheet = new Color32(242, 244, 241, 255), Rule = new Color32(170, 182, 185, 255), Red = new Color32(184, 50, 38, 255),
            BoardColor = new Color32(28, 34, 38, 255), Edge = new Color32(11, 14, 16, 255), Card = new Color32(236, 238, 234, 255),
            Pale = new Color32(223, 230, 230, 255), Blue = new Color32(45, 84, 134, 255), White = new Color32(255, 255, 255, 255),
            TopInk = new Color32(223, 229, 230, 255), Track = new Color32(210, 218, 217, 255), Slate = new Color32(58, 72, 83, 255);
        internal const int Bold = 1, Right = 2, Center = 4, OneLine = 8;
        internal const int MinScale = 80, MaxScale = 150;
        internal static float Scale = 1f;
        private static UITextureAtlas atlas;
        private static Texture2D texture, grainSize;
        private static UIFont bold;

        internal static int ValidScale(int percent)
        {
            return percent < MinScale || percent > MaxScale ? 100 : (percent + 2) / 5 * 5;
        }

        internal static UITextureAtlas Atlas
        {
            get
            {
                if (atlas != null) return atlas;
                Release();
                texture = Load("CivicPressure.ui-atlas.png");
                if (texture == null) throw new InvalidDataException("ui-atlas.png is missing");
                // UITiledSprite takes its tile size from the sprite's own texture.
                grainSize = new Texture2D(64, 64, TextureFormat.ARGB32, false);
                atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
                atlas.name = "CivicPressurePaper";
                Material material = new Material(UIView.GetAView().defaultAtlas.material);
                material.mainTexture = texture;
                atlas.material = material;
                List<UITextureAtlas.SpriteInfo> sprites = new List<UITextureAtlas.SpriteInfo>();
                for (int i = 0; i < PaperAtlas.Names.Length; i++)
                {
                    string name = PaperAtlas.Names[i];
                    float x = PaperAtlas.Regions[i * 4], y = PaperAtlas.Regions[i * 4 + 1], w = PaperAtlas.Regions[i * 4 + 2], h = PaperAtlas.Regions[i * 4 + 3];
                    UITextureAtlas.SpriteInfo sprite = new UITextureAtlas.SpriteInfo();
                    sprite.name = name; sprite.texture = name == "grain" ? grainSize : texture;
                    sprite.region = new Rect(x / PaperAtlas.Size, 1 - (y + h) / PaperAtlas.Size, w / PaperAtlas.Size, h / PaperAtlas.Size);
                    if (w == 12) sprite.border = new RectOffset(2, 2, 2, 3); // Sliced buttons.
                    sprites.Add(sprite);
                }
                atlas.AddSprites(sprites);
                return atlas;
            }
        }

        internal static Texture2D Load(string resource)
        {
            using (Stream stream = typeof(Paper).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) return null;
                byte[] bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length) { int count = stream.Read(bytes, read, bytes.Length - read); if (count <= 0) break; read += count; }
                Texture2D loaded = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                loaded.name = resource; loaded.wrapMode = TextureWrapMode.Clamp;
                if (loaded.LoadImage(bytes)) return loaded;
                UnityEngine.Object.Destroy(loaded);
                return null;
            }
        }

        internal static void Release()
        {
            if (atlas != null) { if (atlas.material != null) UnityEngine.Object.Destroy(atlas.material); UnityEngine.Object.Destroy(atlas); }
            if (texture != null) UnityEngine.Object.Destroy(texture);
            if (grainSize != null) UnityEngine.Object.Destroy(grainSize);
            atlas = null; texture = null; grainSize = null; bold = null;
        }

        private static UIFont Font(bool heavy)
        {
            UIFont normal = UIView.GetAView().defaultFont;
            if (!heavy) return normal;
            if (bold == null)
            {
                bold = normal;
                foreach (UIFont font in Resources.FindObjectsOfTypeAll<UIFont>())
                    // The heavier face is used only when it can also write this language.
                    if (font != null && font.name == "OpenSans-Semibold" && font.baseFont != null && font.baseFont.HasCharacter(L.T("민원")[0])) { bold = font; break; }
            }
            return bold;
        }
        internal static void LanguageChanged() { bold = null; drops.Clear(); }

        // The visible UI area. The view's fixed width stays 1920 on every screen, so on 16:10 it lies past the right edge.
        internal static Vector2 ViewSize { get { return UIView.GetAView().GetScreenResolution(); } }

        // The chosen size, lowered when the largest window (help, 520 x 600) would not fit this screen.
        internal static float FitScale { get { Vector2 view = ViewSize; return Mathf.Max(.5f, Mathf.Min(UnrestSettings.UiScale / 100f, Mathf.Min(view.x / 530, (view.y - 52) / 600))); } }

        // ---- Shapes ----
        internal static T Place<T>(T c, float x, float y, float w, float h) where T : UIComponent
        {
            c.size = new Vector2(Mathf.Round(w * Scale), Mathf.Round(h * Scale));
            c.relativePosition = new Vector3(Mathf.Round(x * Scale), Mathf.Round(y * Scale));
            return c;
        }

        internal static UISprite Picture(UIComponent parent, string sprite, float x, float y, float w, float h)
        {
            UISprite s = parent.AddUIComponent<UISprite>();
            s.atlas = Atlas; s.spriteName = sprite; s.isInteractive = false;
            return Place(s, x, y, w, h);
        }

        internal static UISprite Fill(UIComponent parent, float x, float y, float w, float h, Color32 color)
        {
            UISprite s = Picture(parent, "white", x, y, w, h);
            // Hairlines keep at least one pixel at small scales.
            s.size = new Vector2(Mathf.Max(1, s.width), Mathf.Max(1, s.height));
            s.color = color;
            return s;
        }

        internal static void Frame(UIComponent parent, float x, float y, float w, float h, Color32 color)
        {
            Fill(parent, x, y, w, 1, color); Fill(parent, x, y + h - 1, w, 1, color);
            Fill(parent, x, y, 1, h, color); Fill(parent, x + w - 1, y, 1, h, color);
        }

        internal static void Art(UIComponent parent, string key, float x, float y, float w)
        {
            float h = w * 110 / 148;
            Picture(parent, (w <= 80 ? "thumb." : "art.") + key, x, y, w, h);
            Frame(parent, x, y, w, h, Ink);
        }

        internal static void Grain(UIComponent parent, float x, float y, float w, float h)
        {
            UITiledSprite s = parent.AddUIComponent<UITiledSprite>();
            s.atlas = Atlas; s.spriteName = "grain"; s.isInteractive = false;
            Place(s, x, y, w, h);
        }

        // ---- Text ----
        internal static Vector2 Measure(string text, float width, float px, int style)
        {
            UIFont font = Font((style & Bold) != 0);
            using (UIFontRenderer renderer = font.ObtainRenderer())
            {
                renderer.textScale = px * Scale / font.size; renderer.pixelRatio = 1f;
                renderer.wordWrap = (style & OneLine) == 0; renderer.multiLine = true;
                renderer.maxSize = new Vector2((style & OneLine) != 0 ? 100000 : width * Scale, 100000);
                Vector2 m = renderer.MeasureString(text);
                return new Vector2(m.x / Scale, m.y / Scale);
            }
        }

        // The game's font renderer places the baseline by the font's own size, not the drawn one, so letters sit too high,
        // most of all in Korean, Chinese and Japanese. Returns how far to push text down to centre it in its line.
        private static readonly Dictionary<int, int> drops = new Dictionary<int, int>();
        private static int Drop(UIFont font, float textScale)
        {
            UIDynamicFont f = font as UIDynamicFont;
            if (f == null || f.baseFont == null) return 0;
            int drawn = Mathf.CeilToInt(f.size * textScale), key = drawn * 2 + (font == Font(false) ? 0 : 1), drop;
            if (drops.TryGetValue(key, out drop)) return drop;
            char sample = L.T("민원")[0]; CharacterInfo ink;
            f.baseFont.RequestCharactersInTexture(sample.ToString(), drawn, FontStyle.Normal);
            if (!f.baseFont.GetCharacterInfo(sample, out ink, drawn, FontStyle.Normal)) return 0;
            float top = drawn - f.size + f.baseFont.ascent - f.Descent - ink.maxY;
            drop = Mathf.Clamp(Mathf.RoundToInt((f.baseline * textScale - (ink.maxY - ink.minY)) / 2 - top), 0, drawn);
            return drops[key] = drop;
        }

        // Where the heavier face cannot write the language, the regular one is drawn twice, one pixel apart.
        private static bool Doubled(int style) { return (style & Bold) != 0 && Font(true) == Font(false); }

        internal static void Tint(UILabel label, Color32 color) { label.textColor = color; label.dropShadowColor = color; }

        // Returns the label; its height is the measured height. OneLine text shrinks first, then is cut with an ellipsis.
        internal static UILabel Text(UIComponent parent, string text, float x, float y, float w, float px, Color32 color, int style)
        {
            UILabel label = parent.AddUIComponent<UILabel>();
            label.autoSize = false; label.isInteractive = false; Tint(label, color);
            label.font = Font((style & Bold) != 0);
            label.wordWrap = (style & OneLine) == 0;
            label.textAlignment = (style & Right) != 0 ? UIHorizontalAlignment.Right : (style & Center) != 0 ? UIHorizontalAlignment.Center : UIHorizontalAlignment.Left;
            Place(label, x, y, w, 10);
            Write(label, text, px, style);
            return label;
        }

        internal static void Write(UILabel label, string text, float px, int style)
        {
            if (text == null) text = "";
            float w = label.width / Scale, size = px;
            Vector2 m = Measure(text.Length == 0 ? " " : text, w, size, style);
            if ((style & OneLine) != 0 && m.x > w)
            {
                size = Mathf.Max(px * .8f, px * w / m.x * .98f);
                string full = text;
                while (text.Length > 2 && Measure(text, w, size, style).x > w) text = text.Substring(0, text.Length - 2).TrimEnd() + "…";
                if (text != full && !label.isInteractive) { label.isInteractive = true; Wheel(label); }
                if (text != full) label.tooltip = full;
                m = Measure(text, w, size, style);
            }
            label.textScale = size * Scale / label.font.size;
            label.height = Mathf.Ceil(m.y * Scale) + 1;
            label.padding = new RectOffset(0, 0, Drop(label.font, label.textScale), 0);
            label.useDropShadow = Doubled(style); label.dropShadowOffset = new Vector2(1, 0);
            if (label.text != text) label.text = text;
        }

        internal static float Height(UIComponent c) { return c.height / Scale; }

        // ---- Buttons ----
        internal static UIButton Button(UIComponent parent, string text, float x, float y, float w, float h, string look, MouseEventHandler click)
        {
            bool dark = look != "b";
            UIButton button = Hit(parent, x, y, w, h, click);
            button.normalBgSprite = button.focusedBgSprite = look;
            button.hoveredBgSprite = button.pressedBgSprite = look + ".over"; button.disabledBgSprite = "b.off";
            button.color = button.hoveredColor = button.pressedColor = button.focusedColor = button.disabledColor = White;
            button.textColor = button.hoveredTextColor = button.pressedTextColor = button.focusedTextColor = dark ? White : Ink;
            button.disabledTextColor = new Color32(140, 152, 158, 255);
            button.textHorizontalAlignment = UIHorizontalAlignment.Center; button.textVerticalAlignment = UIVerticalAlignment.Middle;
            int style = dark ? Bold : 0;
            float px = look == "pol" && h > 40 ? 17 : 14, room = w - 12;
            Vector2 one = Measure(text, 0, px, style | OneLine);
            button.font = Font(dark);
            if (one.x > room)
            {
                float fit = px * room / one.x;
                if (fit >= 11.5f) px = fit;
                else { button.wordWrap = true; px = 12; while (px > 9 && Measure(text, room, px, style).y > h - 4) px -= .5f; }
            }
            button.textScale = px * Scale / button.font.size;
            Settle(button);
            if (Doubled(style)) { button.useDropShadow = true; button.dropShadowColor = White; button.dropShadowOffset = new Vector2(1, 0); }
            button.text = text;
            return button;
        }

        // Button text is centred in what the padding leaves, so twice the drop moves it by the drop.
        internal static void Settle(UIButton button) { button.textPadding = new RectOffset(0, 0, Drop(button.font, button.textScale) * 2, 0); }

        // Transparent clickable area; rows add their own text on top of it.
        internal static UIButton Hit(UIComponent parent, float x, float y, float w, float h, MouseEventHandler click)
        {
            UIButton button = parent.AddUIComponent<UIButton>();
            button.atlas = Atlas; button.canFocus = false; button.autoSize = false;
            Place(button, x, y, w, h);
            if (click != null) button.eventClick += click;
            Wheel(button);
            return button;
        }

        // The game does not pass the mouse wheel from a clickable child on to its scrolling column.
        internal static void Wheel(UIComponent c)
        {
            UIScrollablePanel column = c.parent as UIScrollablePanel;
            if (column == null) return;
            c.eventMouseWheel += delegate(UIComponent s, UIMouseEventParameter p) {
                if (p.used) return;
                column.scrollPosition -= new Vector2(0, column.scrollWheelAmount * p.wheelDelta); p.Use();
            };
        }

        internal static UIButton RowHit(UIComponent parent, float x, float y, float w, float h, MouseEventHandler click)
        {
            UIButton button = Hit(parent, x, y, w, h, click);
            button.hoveredBgSprite = button.pressedBgSprite = "white";
            button.hoveredColor = button.pressedColor = Pale;
            return button;
        }

        // Plain text that acts as a link: on the dark top bar or in the paper.
        internal static UIButton Link(UIComponent parent, string text, float x, float y, float w, float h, float px, Color32 color, MouseEventHandler click)
        {
            UIButton button = Hit(parent, x, y, w, h, click);
            button.hoveredBgSprite = button.pressedBgSprite = "white";
            button.hoveredColor = button.pressedColor = color.r > 128 ? new Color32(57, 68, 75, 255) : Pale;
            button.textColor = button.hoveredTextColor = button.pressedTextColor = button.focusedTextColor = color;
            button.textHorizontalAlignment = UIHorizontalAlignment.Center; button.textVerticalAlignment = UIVerticalAlignment.Middle;
            button.font = Font(false);
            float wide = Measure(text, 0, px, OneLine).x;
            if (wide > w - 4) px *= (w - 4) / wide;
            button.textScale = px * Scale / button.font.size;
            Settle(button);
            button.text = text;
            return button;
        }

        // ---- Boards ----
        // Dark board with a tag in its top bar and a sheet of paper below. Returns the paper panel.
        internal static UIPanel Board(UIPanel board, float w, float h, Color32 tabColor, string tag, out float tagEnd)
        {
            board.size = new Vector2(Mathf.Round(w * Scale), Mathf.Round(h * Scale));
            Fill(board, 0, 0, w, h, Edge);
            Fill(board, 1, 1, w - 2, h - 2, BoardColor); Fill(board, 0, 0, w, 1, new Color32(75, 85, 91, 255));
            Grain(board, 1, 1, w - 2, h - 2);
            float text = Mathf.Min(Measure(tag, 0, 14, Bold | OneLine).x + 1, 170);
            Fill(board, 10, 7, text + 24, 22, Card); Fill(board, 10, 7, 7, 22, tabColor);
            Text(board, tag, 25, 9, text + 2, 14, Ink, Bold | OneLine);
            tagEnd = 10 + text + 24;
            UIPanel inner = board.AddUIComponent<UIPanel>();
            Place(inner, 9, 36, w - 18, h - 45);
            Fill(inner, 0, 0, w - 18, h - 45, Sheet);
            Picture(inner, "corner", 0, 0, 10, 10);
            Picture(inner, "corner", w - 28, h - 55, 10, 10).flip = UISpriteFlip.FlipHorizontal | UISpriteFlip.FlipVertical;
            return inner;
        }

        // Scrolling column. Clickable parts are direct children; see Wheel.
        internal static UIScrollablePanel Scroll(UIComponent parent, float x, float y, float w, float h)
        {
            UIScrollablePanel body = parent.AddUIComponent<UIScrollablePanel>();
            Place(body, x, y, w, h);
            body.clipChildren = true; body.autoLayout = false; body.builtinKeyNavigation = true; body.useScrollMomentum = false;
            // The game moves the topmost child to the very top; this invisible one keeps the margin above the text.
            Place(body.AddUIComponent<UIPanel>(), 0, 0, 1, 1).isInteractive = false;
            body.scrollWheelDirection = UIOrientation.Vertical; body.scrollWheelAmount = Mathf.RoundToInt(40 * Scale);
            return body;
        }

        // Slim scrollbar, added after the content so its size is known.
        internal static void Bar(UIScrollablePanel body, float x, float y, float h, float content)
        {
            if (content <= h) return;
            UIScrollbar bar = body.parent.AddUIComponent<UIScrollbar>();
            bar.orientation = UIOrientation.Vertical; bar.stepSize = 1; bar.incrementAmount = 40 * Scale;
            Place(bar, x, y, 6, h);
            UISlicedSprite track = bar.AddUIComponent<UISlicedSprite>();
            track.atlas = Atlas; track.spriteName = "white"; track.color = Track;
            Place(track, 0, 0, 6, h);
            UISlicedSprite thumb = track.AddUIComponent<UISlicedSprite>();
            thumb.atlas = Atlas; thumb.spriteName = "white"; thumb.color = new Color32(139, 153, 158, 255);
            Place(thumb, 0, 0, 6, 24);
            bar.trackObject = track; bar.thumbObject = thumb;
            body.verticalScrollbar = bar;
        }
    }
}
