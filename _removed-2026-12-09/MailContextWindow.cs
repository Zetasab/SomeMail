using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SomeMail.Services;

namespace SomeMail.Views;

// Ventana de prueba: enseña tal cual lo que la app puede leer del correo abierto en Gmail
public sealed class MailContextWindow : Window
{
    public MailContextWindow(Window owner, string accountName, string json)
    {
        Owner = owner;
        Title = Loc.Format("Context.Title", accountName);
        Icon = IconFactory.WindowIcon;
        Width = 820;
        Height = 680;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeService.ApplyWindowBackground(this);

        var report = Format(json);
        var text = new TextBox
        {
            Text = report,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            AcceptsReturn = true,
        };

        var copy = new Button { Content = Loc.Get("Context.Copy"), Padding = new Thickness(16, 6, 16, 6) };
        copy.Click += (_, _) => Clipboard.SetText(report);
        var close = new Button
        {
            Content = Loc.Get("Context.Close"),
            Padding = new Thickness(16, 6, 16, 6),
            Margin = new Thickness(8, 0, 0, 0),
            IsCancel = true,
        };
        close.Click += (_, _) => Close();

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
        };
        buttons.Children.Add(copy);
        buttons.Children.Add(close);
        DockPanel.SetDock(buttons, Dock.Bottom);

        var root = new DockPanel { Margin = new Thickness(16) };
        root.Children.Add(buttons);
        root.Children.Add(text);
        Content = root;
    }

    private static string Format(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var sb = new StringBuilder();
            if (Str(r, "error") is { Length: > 0 } error)
            {
                return Loc.Format("Context.Error", error);
            }

            sb.AppendLine($"{Loc.Get("Context.Subject")}: {Str(r, "subject")}");
            sb.AppendLine($"URL: {Str(r, "url")}");
            sb.AppendLine();

            if (r.TryGetProperty("people", out var people) && people.GetArrayLength() > 0)
            {
                sb.AppendLine($"== {Loc.Get("Context.People")} ({people.GetArrayLength()})");
                foreach (var p in people.EnumerateArray())
                {
                    sb.AppendLine($"  {p.GetString()}");
                }

                sb.AppendLine();
            }

            if (r.TryGetProperty("messages", out var messages))
            {
                sb.AppendLine($"== {Loc.Get("Context.Messages")} ({messages.GetArrayLength()})");
                var i = 0;
                foreach (var m in messages.EnumerateArray())
                {
                    i++;
                    var state = m.TryGetProperty("expanded", out var exp) && exp.GetBoolean()
                        ? Loc.Get("Context.Expanded")
                        : Loc.Get("Context.Collapsed");
                    sb.AppendLine();
                    sb.AppendLine($"--- {i}. {Str(m, "from")} <{Str(m, "email")}> · {Str(m, "date")} · {state}");
                    var visible = Str(m, "visibleText");
                    var full = Str(m, "fullText");
                    sb.AppendLine($"[{Loc.Get("Context.Visible")}, {visible.Length}]");
                    sb.AppendLine(visible.Length > 0 ? visible : "—");
                    if (full != visible)
                    {
                        sb.AppendLine($"[{Loc.Get("Context.InHtml")}, {full.Length}]");
                        sb.AppendLine(full.Length > 0 ? full : "—");
                    }
                }

                sb.AppendLine();
            }

            if (r.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.String)
            {
                sb.AppendLine($"== {Loc.Get("Context.Draft")}");
                sb.AppendLine(draft.GetString());
                sb.AppendLine();
            }

            var panelVisible = Str(r, "panelVisible");
            var panelFull = Str(r, "panelFull");
            sb.AppendLine($"== {Loc.Get("Context.PanelVisible")} ({panelVisible.Length})");
            sb.AppendLine(panelVisible);
            sb.AppendLine();
            sb.AppendLine($"== {Loc.Get("Context.PanelFull")} ({panelFull.Length})");
            sb.AppendLine(panelFull);
            return sb.ToString();
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
