using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BibliotecaVR
{
    /// <summary>
    /// Traduce el HTML básico que devuelve la API de la biblioteca (p, div, h1-h6,
    /// b, strong, i, em, u, s, mark, ul/li, br, span con estilos...) a etiquetas
    /// que TextMeshPro entiende, para que el contenido de las páginas se vea con
    /// formato en lugar de mostrar las etiquetas tal cual.
    ///
    /// Uso:
    ///   lecturaTexto.text = HtmlToTmpConverter.Convert(pagina.texto);
    ///
    /// El componente TextMeshPro debe tener "Rich Text" activado.
    /// </summary>
    public static class HtmlToTmpConverter
    {
        private const string HeadingColor = "#7FD4FF";
        private const string HeadingColorSoft = "#C7E8FF";
        private const string QuoteColor = "#AFC0D6";
        private const string CodeColor = "#FFD08A";
        private const string LinkColor = "#7FD4FF";
        private const string MarkColor = "#FFD54F66";
        private const string Bullet = "• ";

        private static readonly string[] HeadingSizes = { "170", "150", "135", "122", "112", "106" };

        private static readonly Regex ScriptStyleRegex = new Regex(
            @"<(script|style)\b[^>]*>.*?</\1\s*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex CommentRegex = new Regex(@"<!--.*?-->", RegexOptions.Singleline);
        private static readonly Regex WhitespaceRegex = new Regex(@"[ \t\r\n]+");
        private static readonly Regex SpacesAroundBreaksRegex = new Regex(@"[ \t]*<br>[ \t]*", RegexOptions.IgnoreCase);
        private static readonly Regex ManyBreaksRegex = new Regex(@"(?:<br>){3,}", RegexOptions.IgnoreCase);
        private static readonly Regex LeadingBreaksRegex = new Regex(@"^(?:<br>)+", RegexOptions.IgnoreCase);
        private static readonly Regex TrailingBreaksRegex = new Regex(@"(?:<br>)+$", RegexOptions.IgnoreCase);
        private static readonly Regex EntityRegex = new Regex(@"&(#x[0-9A-Fa-f]+|#[0-9]+|[A-Za-z][A-Za-z0-9]+);");
        private static readonly Regex RgbColorRegex = new Regex(
            @"rgba?\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*(?:,\s*[\d.]+\s*)?\)");

        private struct OpenTag
        {
            public string Name;
            public string Close;
            public int BreakAfter;
        }

        public static string Convert(string rawHtml)
        {
            if (string.IsNullOrWhiteSpace(rawHtml))
                return string.Empty;

            var html = rawHtml.Replace("\r\n", "\n").Replace('\r', '\n');
            html = CommentRegex.Replace(html, string.Empty);
            html = ScriptStyleRegex.Replace(html, string.Empty);

            var output = new StringBuilder(html.Length + 64);
            var stack = new List<OpenTag>();
            var preDepth = 0;
            var index = 0;

            while (index < html.Length)
            {
                var tagStart = html.IndexOf('<', index);
                if (tagStart < 0)
                {
                    AppendText(output, html.Substring(index), preDepth > 0);
                    break;
                }

                if (tagStart > index)
                    AppendText(output, html.Substring(index, tagStart - index), preDepth > 0);

                var tagEnd = html.IndexOf('>', tagStart + 1);
                if (tagEnd < 0)
                {
                    AppendText(output, html.Substring(tagStart), preDepth > 0);
                    break;
                }

                var inside = html.Substring(tagStart + 1, tagEnd - tagStart - 1).Trim();
                index = tagEnd + 1;

                // Declaraciones tipo <!DOCTYPE ...> o <?xml ...> se ignoran.
                if (inside.StartsWith("!") || inside.StartsWith("?"))
                    continue;

                // Un "<" que no abre una etiqueta real (ej. "5 < 10") cuenta como texto.
                if (!LooksLikeTag(inside))
                {
                    AppendText(output, html.Substring(tagStart, tagEnd - tagStart + 1), preDepth > 0);
                    continue;
                }

                var closing = inside[0] == '/';
                var selfClosing = inside[inside.Length - 1] == '/';

                var tag = inside;
                if (closing)
                    tag = tag.Substring(1).TrimStart();
                if (selfClosing && tag.Length > 0)
                    tag = tag.Substring(0, tag.Length - 1).TrimEnd();

                if (tag.Length == 0)
                    continue;

                var name = ReadTagName(tag);
                if (name.Length == 0)
                    continue;

                var attributes = tag.Substring(name.Length);

                if (closing)
                {
                    if (name == "pre" && preDepth > 0)
                        preDepth--;

                    HandleClose(output, stack, name);
                }
                else
                {
                    HandleOpen(output, stack, name, attributes, ref preDepth);

                    if (selfClosing)
                        HandleClose(output, stack, name);
                }
            }

            // Cierra las etiquetas que hayan quedado abiertas (HTML incompleto).
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (!string.IsNullOrEmpty(stack[i].Close))
                    output.Append(stack[i].Close);
            }

            var result = output.ToString();
            result = SpacesAroundBreaksRegex.Replace(result, "<br>");
            result = ManyBreaksRegex.Replace(result, "<br><br>");
            result = LeadingBreaksRegex.Replace(result, string.Empty);
            result = TrailingBreaksRegex.Replace(result, string.Empty);

            return result.Trim();
        }

        private static void HandleOpen(
            StringBuilder output,
            List<OpenTag> stack,
            string name,
            string attributes,
            ref int preDepth)
        {
            switch (name)
            {
                case "br":
                    output.Append("<br>");
                    return;

                case "hr":
                    AppendBreak(output, 2);
                    output.Append("——————————————");
                    AppendBreak(output, 1);
                    return;

                // Bloques: cada uno empieza en línea nueva (párrafo separado).
                case "p":
                case "div":
                case "section":
                case "article":
                case "header":
                case "footer":
                case "main":
                case "aside":
                case "nav":
                case "figure":
                case "table":
                case "thead":
                case "tbody":
                case "tfoot":
                case "ul":
                case "ol":
                    AppendBreak(output, 2);
                    stack.Add(new OpenTag { Name = name });
                    return;

                case "li":
                    AppendBreak(output, 1);
                    output.Append(Bullet);
                    stack.Add(new OpenTag { Name = name });
                    return;

                case "tr":
                case "td":
                case "th":
                    AppendBreak(output, 1);
                    stack.Add(new OpenTag { Name = name });
                    return;

                case "h1":
                case "h2":
                case "h3":
                case "h4":
                case "h5":
                case "h6":
                {
                    var level = name[1] - '0';
                    AppendBreak(output, 2);
                    output.Append("<size=").Append(HeadingSizes[level - 1]).Append("%>");
                    output.Append("<b><color=").Append(level <= 2 ? HeadingColor : HeadingColorSoft).Append('>');
                    stack.Add(new OpenTag
                    {
                        Name = name,
                        Close = "</color></b></size>",
                        BreakAfter = 1
                    });
                    return;
                }

                case "blockquote":
                    AppendBreak(output, 2);
                    output.Append("<indent=6%><i><color=").Append(QuoteColor).Append('>');
                    stack.Add(new OpenTag
                    {
                        Name = name,
                        Close = "</color></i></indent>",
                        BreakAfter = 1
                    });
                    return;

                case "pre":
                    AppendBreak(output, 2);
                    output.Append("<color=").Append(CodeColor).Append('>');
                    stack.Add(new OpenTag
                    {
                        Name = name,
                        Close = "</color>",
                        BreakAfter = 1
                    });
                    preDepth++;
                    return;

                case "figcaption":
                    AppendBreak(output, 1);
                    output.Append("<i><color=").Append(QuoteColor).Append('>');
                    stack.Add(new OpenTag
                    {
                        Name = name,
                        Close = "</color></i>",
                        BreakAfter = 1
                    });
                    return;

                case "b":
                case "strong":
                    output.Append("<b>");
                    stack.Add(new OpenTag { Name = name, Close = "</b>" });
                    return;

                case "i":
                case "em":
                    output.Append("<i>");
                    stack.Add(new OpenTag { Name = name, Close = "</i>" });
                    return;

                case "u":
                case "ins":
                    output.Append("<u>");
                    stack.Add(new OpenTag { Name = name, Close = "</u>" });
                    return;

                case "s":
                case "del":
                case "strike":
                    output.Append("<s>");
                    stack.Add(new OpenTag { Name = name, Close = "</s>" });
                    return;

                case "sup":
                    output.Append("<sup>");
                    stack.Add(new OpenTag { Name = name, Close = "</sup>" });
                    return;

                case "sub":
                    output.Append("<sub>");
                    stack.Add(new OpenTag { Name = name, Close = "</sub>" });
                    return;

                case "mark":
                    output.Append("<mark=").Append(MarkColor).Append('>');
                    stack.Add(new OpenTag { Name = name, Close = "</mark>" });
                    return;

                case "code":
                case "kbd":
                case "samp":
                case "var":
                    output.Append("<color=").Append(CodeColor).Append('>');
                    stack.Add(new OpenTag { Name = name, Close = "</color>" });
                    return;

                case "small":
                    output.Append("<size=85%>");
                    stack.Add(new OpenTag { Name = name, Close = "</size>" });
                    return;

                case "big":
                    output.Append("<size=115%>");
                    stack.Add(new OpenTag { Name = name, Close = "</size>" });
                    return;

                case "span":
                    AppendStyleTags(output, stack, name, GetAttribute(attributes, "style"));
                    return;

                case "font":
                {
                    var color = ParseCssColor(GetAttribute(attributes, "color"));
                    if (color != null)
                    {
                        output.Append("<color=#").Append(color).Append('>');
                        stack.Add(new OpenTag { Name = name, Close = "</color>" });
                    }
                    else
                    {
                        stack.Add(new OpenTag { Name = name });
                    }

                    return;
                }

                case "a":
                {
                    var href = GetAttribute(attributes, "href");
                    if (!string.IsNullOrEmpty(href))
                    {
                        output.Append("<color=").Append(LinkColor).Append("><u>");
                        stack.Add(new OpenTag { Name = name, Close = "</u></color>" });
                    }
                    else
                    {
                        stack.Add(new OpenTag { Name = name });
                    }

                    return;
                }

                // Etiquetas sin contenido (img, input, etc.): se ignoran.
                case "img":
                case "input":
                case "meta":
                case "link":
                case "col":
                case "colgroup":
                case "wbr":
                case "source":
                    return;

                default:
                    // Etiqueta desconocida: se deja pasar el texto, sin abrir nada.
                    return;
            }
        }

        private static void AppendStyleTags(StringBuilder output, List<OpenTag> stack, string name, string style)
        {
            if (string.IsNullOrEmpty(style))
            {
                stack.Add(new OpenTag { Name = name });
                return;
            }

            var closers = new List<string>();
            var declarations = style.Split(';');

            foreach (var declaration in declarations)
            {
                var colon = declaration.IndexOf(':');
                if (colon < 0)
                    continue;

                var property = declaration.Substring(0, colon).Trim().ToLowerInvariant();
                var value = declaration.Substring(colon + 1).Trim().ToLowerInvariant();

                switch (property)
                {
                    case "color":
                    {
                        var color = ParseCssColor(value);
                        if (color != null)
                        {
                            output.Append("<color=#").Append(color).Append('>');
                            closers.Add("</color>");
                        }

                        break;
                    }

                    case "background-color":
                    case "background":
                    {
                        var background = ParseCssColor(value);
                        if (background != null)
                        {
                            output.Append("<mark=#").Append(WithAlpha(background, "66")).Append('>');
                            closers.Add("</mark>");
                        }

                        break;
                    }

                    case "font-weight":
                        if (IsBold(value))
                        {
                            output.Append("<b>");
                            closers.Add("</b>");
                        }

                        break;

                    case "font-style":
                        if (value.Contains("italic") || value.Contains("oblique"))
                        {
                            output.Append("<i>");
                            closers.Add("</i>");
                        }

                        break;

                    case "text-decoration":
                    case "text-decoration-line":
                        if (value.Contains("underline"))
                        {
                            output.Append("<u>");
                            closers.Add("</u>");
                        }

                        if (value.Contains("line-through"))
                        {
                            output.Append("<s>");
                            closers.Add("</s>");
                        }

                        break;
                }
            }

            if (closers.Count == 0)
            {
                stack.Add(new OpenTag { Name = name });
                return;
            }

            // Los cierres van en orden inverso al de apertura.
            closers.Reverse();
            var close = new StringBuilder();
            foreach (var closer in closers)
                close.Append(closer);

            stack.Add(new OpenTag { Name = name, Close = close.ToString() });
        }

        private static void HandleClose(StringBuilder output, List<OpenTag> stack, string name)
        {
            var match = -1;
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].Name == name)
                {
                    match = i;
                    break;
                }
            }

            // Etiqueta de cierre sin apertura: se ignora.
            if (match < 0)
                return;

            // Cierra también las etiquetas que quedaron anidadas sin cerrar.
            for (var i = stack.Count - 1; i >= match; i--)
            {
                var open = stack[i];

                if (!string.IsNullOrEmpty(open.Close))
                    output.Append(open.Close);

                if (open.BreakAfter > 0)
                    AppendBreak(output, open.BreakAfter);

                stack.RemoveAt(i);
            }
        }

        private static void AppendBreak(StringBuilder output, int count)
        {
            for (var i = 0; i < count; i++)
                output.Append("<br>");
        }

        private static void AppendText(StringBuilder output, string text, bool preformatted)
        {
            if (text.Length == 0)
                return;

            if (!preformatted)
                text = WhitespaceRegex.Replace(text, " ");

            // Evita duplicar el espacio al unir dos fragmentos de texto.
            if (!preformatted && output.Length > 0 && output[output.Length - 1] == ' ' &&
                text.Length > 0 && text[0] == ' ')
            {
                text = text.Substring(1);
            }

            if (text.Length == 0)
                return;

            text = DecodeEntities(text);

            // Un "<" suelto no debe interpretarse como etiqueta de TMP.
            if (text.IndexOf('<') >= 0)
                text = "<noparse>" + text + "</noparse>";

            output.Append(text);
        }

        private static string DecodeEntities(string text)
        {
            if (text.IndexOf('&') < 0)
                return text;

            return EntityRegex.Replace(text, match =>
            {
                var entity = match.Groups[1].Value;

                if (entity[0] == '#')
                {
                    try
                    {
                        var code = entity.Length > 1 && (entity[1] == 'x' || entity[1] == 'X')
                            ? int.Parse(entity.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                            : int.Parse(entity.Substring(1), CultureInfo.InvariantCulture);

                        if (code > 0 && code <= 0x10FFFF)
                            return char.ConvertFromUtf32(code);
                    }
                    catch (Exception)
                    {
                        // Entidad numérica inválida: se deja tal cual.
                    }

                    return match.Value;
                }

                switch (entity.ToLowerInvariant())
                {
                    case "amp": return "&";
                    case "lt": return "<";
                    case "gt": return ">";
                    case "quot": return "\"";
                    case "apos": return "'";
                    case "nbsp": return " ";
                    case "ndash": return "–";
                    case "mdash": return "—";
                    case "hellip": return "…";
                    case "lsquo": return "‘";
                    case "rsquo": return "’";
                    case "ldquo": return "“";
                    case "rdquo": return "”";
                    case "laquo": return "«";
                    case "raquo": return "»";
                    case "bull": return "•";
                    case "middot": return "·";
                    case "times": return "×";
                    case "deg": return "°";
                    case "euro": return "€";
                    case "copy": return "©";
                    case "reg": return "®";
                    case "trade": return "™";
                    default: return match.Value;
                }
            });
        }

        private static bool LooksLikeTag(string inside)
        {
            var i = 0;
            if (i < inside.Length && inside[i] == '/')
                i++;

            while (i < inside.Length && char.IsWhiteSpace(inside[i]))
                i++;

            return i < inside.Length && char.IsLetter(inside[i]);
        }

        private static string ReadTagName(string tag)
        {
            var length = 0;
            while (length < tag.Length &&
                   (char.IsLetterOrDigit(tag[length]) || tag[length] == '-' || tag[length] == ':'))
            {
                length++;
            }

            return length == 0 ? string.Empty : tag.Substring(0, length).ToLowerInvariant();
        }

        private static string GetAttribute(string attributes, string name)
        {
            if (string.IsNullOrEmpty(attributes))
                return string.Empty;

            var match = Regex.Match(
                attributes,
                @"(?<![-\w])" + Regex.Escape(name) + @"\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)')",
                RegexOptions.IgnoreCase);

            return match.Success ? match.Groups["value"].Value : string.Empty;
        }

        private static bool IsBold(string value)
        {
            if (value == "bold" || value == "bolder")
                return true;

            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight) &&
                   weight >= 600;
        }

        private static string WithAlpha(string color, string fallbackAlpha)
        {
            if (color.Length == 8)
                return color.Substring(0, 6) + color.Substring(6, 2);

            return color.Length == 6 ? color + fallbackAlpha : fallbackAlpha;
        }

        /// <summary>
        /// Devuelve el color en formato "RRGGBB" o "RRGGBBAA", o null si no se reconoce.
        /// </summary>
        private static string ParseCssColor(string value)
        {
            if (string.IsNullOrEmpty(value))
                return null;

            value = value.Trim().Trim('"', '\'').Trim().ToLowerInvariant();

            var important = value.IndexOf('!');
            if (important >= 0)
                value = value.Substring(0, important).Trim();

            if (value.StartsWith("#"))
            {
                var hex = value.Substring(1).Trim();

                if (hex.Length == 3 || hex.Length == 4)
                {
                    var expanded = new StringBuilder(hex.Length * 2);
                    foreach (var character in hex)
                        expanded.Append(character).Append(character);
                    hex = expanded.ToString();
                }

                if (hex.Length == 6 || hex.Length == 8)
                {
                    for (var i = 0; i < hex.Length; i++)
                    {
                        if (!Uri.IsHexDigit(hex[i]))
                            return null;
                    }

                    return hex.ToUpperInvariant();
                }

                return null;
            }

            var rgb = RgbColorRegex.Match(value);
            if (rgb.Success)
            {
                var r = MathfClamp(int.Parse(rgb.Groups[1].Value, CultureInfo.InvariantCulture));
                var g = MathfClamp(int.Parse(rgb.Groups[2].Value, CultureInfo.InvariantCulture));
                var b = MathfClamp(int.Parse(rgb.Groups[3].Value, CultureInfo.InvariantCulture));
                return r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
            }

            switch (value)
            {
                case "black": return "000000";
                case "white": return "FFFFFF";
                case "red": return "FF5555";
                case "green": return "55C878";
                case "blue": return "6EA8FF";
                case "yellow": return "FFE066";
                case "orange": return "FFA64D";
                case "purple": return "B98CFF";
                case "gray":
                case "grey": return "A0A0A0";
                case "silver": return "C0C0C0";
                case "navy": return "3A5FCD";
                case "teal": return "2AA8A8";
                case "maroon": return "A83A3A";
                case "olive": return "A8A83A";
                case "lime": return "7FE05A";
                case "aqua": return "5AE0E0";
                case "fuchsia":
                case "magenta": return "E05AE0";
                case "gold": return "FFD54F";
                case "brown": return "A86B4A";
                case "pink": return "FF9EC4";
                default: return null;
            }
        }

        private static int MathfClamp(int value)
        {
            return value < 0 ? 0 : value > 255 ? 255 : value;
        }
    }
}
