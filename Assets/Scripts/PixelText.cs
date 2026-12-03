using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    public enum PixelTextAlign { Left, Center, Right }

    /// <summary>
    /// Draws text from the project's 5x7 bitmap font atlas as UI quads.
    /// Gives the HUD crisp, genuinely pixelated type without any font import hassle.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PixelText : MaskableGraphic
    {
        public const string GlyphOrder = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,:;!?-+/\\()[]<>=_'\"%#&@$*|";
        public const int GlyphWidth = 5;
        public const int GlyphHeight = 7;
        public const int CellWidth = 8;
        public const int CellHeight = 10;
        public const int Columns = 16;

        [TextArea(1, 6)] public string text = "";
        public Texture fontTexture;
        public int scale = 1;
        public int tracking = 1;
        public PixelTextAlign alignment = PixelTextAlign.Left;
        public int lineSpacing = 3;

        public override Texture mainTexture => fontTexture != null ? fontTexture : Texture2D.whiteTexture;

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            if (fontTexture != null && canvasRenderer != null)
            {
                canvasRenderer.SetTexture(fontTexture);
            }
        }

        public void SetFont(Texture tex)
        {
            fontTexture = tex;
            if (canvasRenderer != null && tex != null) canvasRenderer.SetTexture(tex);
            SetVerticesDirty();
        }

        public void SetText(string value)
        {
            if (text == value) return;
            text = value ?? string.Empty;
            SetVerticesDirty();
        }

        public Vector2 Measure()
        {
            float maxW = 0f;
            float curW = 0f;
            int lines = 1;
            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\n')
                    {
                        lines++;
                        maxW = Mathf.Max(maxW, curW);
                        curW = 0f;
                        continue;
                    }
                    if (c == ' ') { curW += (GlyphWidth + tracking) * scale; continue; }
                    curW += (GlyphWidth + tracking) * scale;
                }
                maxW = Mathf.Max(maxW, curW);
            }
            float lineH = (GlyphHeight + lineSpacing) * scale;
            return new Vector2(maxW, lines * lineH - lineSpacing * scale);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (fontTexture == null || string.IsNullOrEmpty(text)) return;

            float texW = fontTexture.width;
            float texH = fontTexture.height;
            if (texW <= 0f || texH <= 0f) return;

            string[] lines = text.Split('\n');
            float lineH = (GlyphHeight + lineSpacing) * scale;
            Rect r = rectTransform.rect;

            for (int line = 0; line < lines.Length; line++)
            {
                string s = lines[line];
                float lineWidth = 0f;
                for (int i = 0; i < s.Length; i++)
                {
                    if (s[i] == ' ') lineWidth += (GlyphWidth + tracking) * scale;
                    else lineWidth += (GlyphWidth + tracking) * scale;
                }
                if (lineWidth > 0f) lineWidth -= tracking * scale;

                float startX;
                if (alignment == PixelTextAlign.Center) startX = r.center.x - lineWidth * 0.5f;
                else if (alignment == PixelTextAlign.Right) startX = r.xMax - lineWidth;
                else startX = r.xMin;

                float topY = r.yMax - line * lineH;
                float penX = startX;

                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == ' ')
                    {
                        penX += (GlyphWidth + tracking) * scale;
                        continue;
                    }
                    char up = char.ToUpperInvariant(c);
                    int glyph = GlyphOrder.IndexOf(up);
                    if (glyph < 0)
                    {
                        penX += (GlyphWidth + tracking) * scale;
                        continue;
                    }
                    int col = glyph % Columns;
                    int row = glyph / Columns;
                    float u0 = (col * CellWidth) / texW;
                    float u1 = (col * CellWidth + GlyphWidth) / texW;
                    float v1 = 1f - (row * CellHeight) / texH;
                    float v0 = 1f - (row * CellHeight + GlyphHeight) / texH;

                    float x0 = penX;
                    float x1 = penX + GlyphWidth * scale;
                    float y1 = topY;
                    float y0 = topY - GlyphHeight * scale;

                    int vi = vh.currentVertCount;
                    vh.AddVert(new Vector3(x0, y1), color, new Vector2(u0, v1));
                    vh.AddVert(new Vector3(x1, y1), color, new Vector2(u1, v1));
                    vh.AddVert(new Vector3(x1, y0), color, new Vector2(u1, v0));
                    vh.AddVert(new Vector3(x0, y0), color, new Vector2(u0, v0));
                    vh.AddTriangle(vi, vi + 1, vi + 2);
                    vh.AddTriangle(vi, vi + 2, vi + 3);

                    penX += (GlyphWidth + tracking) * scale;
                }
            }
        }
    }
}
