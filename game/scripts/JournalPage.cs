using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Journal → Événements (menu de gauche depuis le 17 décembre 2026 ; avant, une fenêtre ouverte par un bouton de la barre
/// du haut) : les événements datés, le plus récent en haut ; « Voir » ouvre le sujet d'un événement (bâtiment, commune,
/// bilan…). Le journal est marqué comme lu tant que la page est affichée. Lecture seule.
/// </summary>
public partial class JournalPage : ScrollContainer, IMenuPage
{
    private readonly EventJournal _journal = null!;
    private readonly VBoxContainer _list = null!;
    private int _shownCount = -1;
    private JournalEntry? _shownLast;

    public JournalPage(EventJournal journal)
    {
        _journal = journal;
        HorizontalScrollMode = ScrollMode.Disabled;
        var margin = UiTheme.Margin(8);
        AddChild(margin);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);
        // La phrase va à la ligne : le panneau a une largeur fixe (forme des menus, 22 décembre 2026).
        var intro = UiTheme.Caption(
            $"Les {EventJournal.MaxEntries} derniers événements de la partie, le plus récent en haut. Ce qui y va se règle dans la page « Réglage des messages ».");
        intro.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(intro);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        column.AddChild(_list);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public JournalPage() : this(new EventJournal()) { }

    public void Refresh()
    {
        _journal.MarkRead();
        var last = _journal.Entries.Count > 0 ? _journal.Entries[^1] : null;
        if (_journal.Entries.Count == _shownCount && ReferenceEquals(last, _shownLast))
            return;
        _shownCount = _journal.Entries.Count;
        _shownLast = last;
        Fill();
    }

    private void Fill()
    {
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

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
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            text.AddThemeColorOverride("font_color", entry.Weight == EventWeight.Important ? UiTheme.Accent : UiTheme.Text);
            row.AddChild(text);

            if (entry.Open is { } open)
            {
                var show = new Button { Text = "Voir", FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkBegin };
                show.Pressed += () => open();
                row.AddChild(show);
            }

            _list.AddChild(row);
            _list.AddChild(new HSeparator());
        }
    }
}
