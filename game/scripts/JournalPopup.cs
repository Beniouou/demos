using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Le journal des événements à l'écran (décidé le 16 décembre 2026) : ouvert par le bouton « Journal » de la barre du haut,
/// il liste les événements datés, le plus récent en haut ; « Voir » ouvre le sujet d'un événement (bâtiment, commune,
/// bilan…). Lecture seule.
/// </summary>
public partial class JournalPopup : PopupPanel
{
    private EventJournal _journal = null!;
    private VBoxContainer _list = null!;

    public void Init(EventJournal journal)
    {
        _journal = journal;
        Theme = UiTheme.Create();
        Title = "Journal";

        var margin = UiTheme.Margin(10);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);
        column.AddChild(UiTheme.Title("Journal des événements"));
        column.AddChild(UiTheme.Caption($"Les {EventJournal.MaxEntries} derniers événements de la partie, le plus récent en haut."));

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(680, 420),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_list);
    }

    /// <summary>Ouvre le journal sous le bouton qui l'appelle (barre du haut), et le marque comme lu.</summary>
    public void Open(Control anchor)
    {
        Fill();
        _journal.MarkRead();
        var size = new Vector2I(720, 520);
        var position = anchor.GetGlobalPosition() + new Vector2(0, anchor.Size.Y + 6);
        Popup(new Rect2I(new Vector2I(System.Math.Max(0, (int)position.X), System.Math.Max(0, (int)position.Y)), size));
    }

    private void Fill()
    {
        foreach (var child in _list.GetChildren())
            child.QueueFree();

        if (_journal.Entries.Count == 0)
        {
            _list.AddChild(UiTheme.Caption("Aucun événement pour l'instant."));
            return;
        }

        foreach (var entry in _journal.Entries.Reverse())
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var date = UiTheme.Caption(WorldText.DayLabel(entry.Date));
            date.CustomMinimumSize = new Vector2(110, 0);
            row.AddChild(date);

            var text = new Label
            {
                Text = entry.Text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            text.AddThemeColorOverride("font_color", entry.Weight == EventWeight.Important ? UiTheme.Accent : UiTheme.Text);
            row.AddChild(text);

            if (entry.Open is { } open)
            {
                var show = new Button { Text = "Voir", FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
                show.Pressed += () =>
                {
                    Hide();
                    open();
                };
                row.AddChild(show);
            }

            _list.AddChild(row);
            _list.AddChild(new HSeparator());
        }
    }
}
