using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 위자드에서 입력한 메뉴를 "메뉴명 | 가격" 표 형태로 입간판에 표시합니다.
    /// 긴 이름은 여러 줄로 나누고, 가격은 이름의 세로 가운데에 둡니다.
    /// 글자 크기는 TextMeshPro의 Auto Size Min/Max 범위 안에서 정합니다.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class RestaurantMenuSignText : MonoBehaviour
    {
        [Serializable]
        private sealed class MenuCatalog
        {
            public List<MenuEntry> items = new List<MenuEntry>();
        }

        [Serializable]
        private sealed class MenuEntry
        {
            public string name;
            public int price;
        }

        private sealed class MenuRow
        {
            public string name;
            public string price;
            public List<string> lines;
        }

        private const float MeasureFontSize = 1f;
        private const float FontSizeStep = 0.01f;
        private const float WorldUnitsPerFontSize = 0.1f;
        private const float MinNameColumnRatio = 0.4f;
        private const float PipeOverlap = 1.04f;

        [SerializeField] private string fallbackText = "메뉴 준비 중";
        [Tooltip("메뉴 사이의 세로 간격")]
        [SerializeField] private float rowSpacing = 8f;
        [Tooltip("이름, 구분선, 가격 사이의 간격(글자 크기 기준 배수)")]
        [SerializeField] private float columnGap = 0.05f;

        private readonly Dictionary<string, float> glyphWidths = new Dictionary<string, float>();
        private TMP_Text label;
        private string pipeMarkup = "|";

        private void Start()
        {
            ApplyCatalog(PlayerPrefs.GetString(BlockEditorRestaurantProfile.MenuCatalogKey, string.Empty));
        }

        /// <summary>메뉴 저장 데이터를 읽어 간판 글자를 다시 만듭니다.</summary>
        public void ApplyCatalog(string catalogJson)
        {
            label = GetComponent<TMP_Text>();
            float maxSize = label.fontSizeMax;
            float minSize = label.fontSizeMin;

            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;

            List<MenuRow> rows = ReadRows(catalogJson);
            if (rows.Count == 0)
            {
                label.richText = false;
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = maxSize;
                label.text = fallbackText;
                return;
            }

            label.richText = true;
            label.alignment = TextAlignmentOptions.Left;
            label.paragraphSpacing = rowSpacing;

            glyphWidths.Clear();
            label.fontSize = MeasureFontSize;
            float linePitch = label.GetPreferredValues("가\v가").y - label.GetPreferredValues("가").y;
            float lineOffsetEm = linePitch / (MeasureFontSize * WorldUnitsPerFontSize);
            pipeMarkup = BuildPipeMarkup(lineOffsetEm);

            float width = label.rectTransform.rect.width;
            float height = label.rectTransform.rect.height;
            for (float size = maxSize; size >= minSize; size -= FontSizeStep)
            {
                label.fontSize = size;
                label.text = BuildText(rows, size, width, lineOffsetEm);
                label.ForceMeshUpdate();
                if (label.textBounds.size.y <= height)
                    return;
            }

            label.fontSize = minSize;
            label.text = BuildText(rows, minSize, width, lineOffsetEm);
        }

        private static List<MenuRow> ReadRows(string catalogJson)
        {
            List<MenuRow> rows = new List<MenuRow>();
            if (string.IsNullOrWhiteSpace(catalogJson))
                return rows;

            MenuCatalog catalog = JsonUtility.FromJson<MenuCatalog>(catalogJson);
            if (catalog?.items == null)
                return rows;

            foreach (MenuEntry entry in catalog.items)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.name))
                    continue;

                rows.Add(new MenuRow
                {
                    name = entry.name.Trim(),
                    price = entry.price > 0
                        ? entry.price.ToString("N0", CultureInfo.InvariantCulture) + "원"
                        : string.Empty
                });
            }

            return rows;
        }

        private string BuildText(List<MenuRow> rows, float size, float width, float lineOffsetEm)
        {
            float scale = size / MeasureFontSize;
            float gap = columnGap * scale;
            float pipeWidth = Measure("|", scale);

            float priceColumn = 0f;
            foreach (MenuRow row in rows)
                priceColumn = Mathf.Max(priceColumn, Measure(row.price, scale));

            // 메뉴명은 왼쪽 끝, 가격은 오른쪽 끝에 맞추고 구분선은 가격 칸 앞에 세웁니다.
            bool hasPrices = priceColumn > 0f;
            float extras = hasPrices ? gap + pipeWidth + gap + priceColumn : 0f;
            float maxNameWidth = Mathf.Max(width * MinNameColumnRatio, width - extras);
            const float left = 0f;
            float pipeX = width - priceColumn - gap - pipeWidth;

            foreach (MenuRow row in rows)
                row.lines = WrapName(row.name, maxNameWidth, scale);

            // 가격을 줄 사이로 내려도 줄 간격이 벌어지지 않게 고정합니다.
            StringBuilder text = new StringBuilder("<line-height=100%>");
            for (int r = 0; r < rows.Count; r++)
            {
                MenuRow row = rows[r];
                int count = row.lines.Count;
                int priceLine = (count - 1) / 2;
                bool betweenLines = count % 2 == 0;

                if (r > 0)
                    text.Append('\n');

                for (int i = 0; i < count; i++)
                {
                    if (i > 0)
                        text.Append('\v');

                    AppendPosition(text, left, width);
                    text.Append(Escape(row.lines[i]));

                    if (row.price.Length == 0)
                        continue;

                    AppendPosition(text, pipeX, width);
                    text.Append(pipeMarkup);

                    if (i != priceLine)
                        continue;

                    AppendPosition(text, width - Measure(row.price, scale), width);
                    if (betweenLines)
                    {
                        text.Append("<voffset=")
                            .Append((-lineOffsetEm * 0.5f).ToString("F3", CultureInfo.InvariantCulture))
                            .Append("em>").Append(row.price).Append("</voffset>");
                    }
                    else
                    {
                        text.Append(row.price);
                    }
                }
            }

            return text.ToString();
        }

        /// <summary>구분선을 줄 간격만큼 키워 한 메뉴 안에서 끊기지 않고 이어지게 합니다.</summary>
        private string BuildPipeMarkup(float lineOffsetEm)
        {
            TMP_FontAsset font = label.font;
            if (!font.characterLookupTable.TryGetValue('|', out TMP_Character pipe) ||
                !font.characterLookupTable.TryGetValue('가', out TMP_Character reference) ||
                pipe.glyph.metrics.height <= 0f)
            {
                return "|";
            }

            float pointSize = font.faceInfo.pointSize;
            float pipeHeight = pipe.glyph.metrics.height / pointSize;
            float pipeCenter = (pipe.glyph.metrics.horizontalBearingY - pipe.glyph.metrics.height * 0.5f) / pointSize;
            float textCenter = (reference.glyph.metrics.horizontalBearingY - reference.glyph.metrics.height * 0.5f) / pointSize;
            float ratio = lineOffsetEm / pipeHeight * PipeOverlap;

            return "<voffset=" + (textCenter - pipeCenter * ratio).ToString("F3", CultureInfo.InvariantCulture) + "em>" +
                   "<size=" + (ratio * 100f).ToString("F1", CultureInfo.InvariantCulture) + "%>|</size></voffset>";
        }

        private static void AppendPosition(StringBuilder text, float x, float width)
        {
            text.Append("<pos=")
                .Append((x / width * 100f).ToString("F2", CultureInfo.InvariantCulture))
                .Append("%>");
        }

        // 사용자가 입력한 < 가 서식 태그로 해석되지 않게 합니다.
        private static string Escape(string value)
        {
            return value.Replace("<", "<​");
        }

        private List<string> WrapName(string name, float maxWidth, float scale)
        {
            List<string> lines = new List<string>();
            StringBuilder current = new StringBuilder();
            float currentWidth = 0f;
            int lastSpace = -1;

            for (int i = 0; i < name.Length; i++)
            {
                string glyph = char.IsHighSurrogate(name[i]) && i + 1 < name.Length
                    ? name.Substring(i++, 2)
                    : name[i].ToString();
                float glyphWidth = GlyphWidth(glyph) * scale;

                if (current.Length > 0 && currentWidth + glyphWidth > maxWidth)
                {
                    if (lastSpace > 0)
                    {
                        lines.Add(current.ToString(0, lastSpace));
                        string rest = current.ToString(lastSpace + 1, current.Length - lastSpace - 1);
                        current.Clear().Append(rest);
                        currentWidth = Measure(rest, scale);
                    }
                    else
                    {
                        lines.Add(current.ToString());
                        current.Clear();
                        currentWidth = 0f;
                    }
                    lastSpace = -1;
                }

                if (glyph == " ")
                {
                    if (current.Length == 0)
                        continue;
                    lastSpace = current.Length;
                }

                current.Append(glyph);
                currentWidth += glyphWidth;
            }

            if (current.Length > 0)
                lines.Add(current.ToString().TrimEnd());
            return lines;
        }

        private float Measure(string value, float scale)
        {
            float total = 0f;
            for (int i = 0; i < value.Length; i++)
            {
                string glyph = char.IsHighSurrogate(value[i]) && i + 1 < value.Length
                    ? value.Substring(i++, 2)
                    : value[i].ToString();
                total += GlyphWidth(glyph);
            }
            return total * scale;
        }

        private float GlyphWidth(string glyph)
        {
            if (glyphWidths.TryGetValue(glyph, out float width))
                return width;

            float previousSize = label.fontSize;
            label.fontSize = MeasureFontSize;
            bool previousRichText = label.richText;
            label.richText = false;
            // 앞뒤 공백은 폭 계산에서 빠지므로 양쪽에 글자를 두고 뺍니다.
            width = glyph == " "
                ? label.GetPreferredValues("| |").x - label.GetPreferredValues("||").x
                : label.GetPreferredValues(glyph).x;
            label.richText = previousRichText;
            label.fontSize = previousSize;

            glyphWidths[glyph] = width;
            return width;
        }
    }
}
