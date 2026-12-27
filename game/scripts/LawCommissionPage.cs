using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Politics;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Politique → Éditeur de lois : la commission des lois. À gauche, trois boîtes repliables : les changements votés, qui
/// entrent en vigueur le 1er du mois ; les brouillons ; et le catalogue des modèles, rangé par domaine. À droite, la
/// fiche : les briques, et le coût en légitimité par pôle (payé pour un vote, à payer pour un brouillon). Sous la fiche,
/// les décisions, qui passent par le bureau du joueur : créer un brouillon depuis un modèle (au niveau choisi) ou une loi
/// vierge (éditeur libre : nom, domaine, niveau) ; dans un brouillon, renommer la loi, ajouter ou retirer des briques,
/// choisir leur sujet, régler curseurs et cases « verrouillée », le voter ou le supprimer ; annuler un vote. Amender ou
/// abroger une loi en vigueur se fait depuis le code civil.
/// </summary>
public partial class LawCommissionPage : HBoxContainer, IMenuPage
{
    private static readonly Color GroupColor = new("#6b7280");

    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly TreeSheet _schema = null!;
    private readonly VBoxContainer _actions = null!;
    private readonly Label _message = null!;
    // La clé dont les décisions sont affichées : elles ne sont refaites que quand le choix change (sinon un curseur
    // perdrait la souris pendant qu'on le tire).
    private string? _actionsKey;
    // Les logos des pôles que le brouillon affiché modifie, tenus à jour quand on bouge un curseur.
    private HBoxContainer? _draftPoles;
    private string _draftPolesKey = "";
    // L'alerte des lois sur l'énergie, juste au-dessus de « Voter », et la dernière estimation du moteur : elle parcourt toute la
    // nation, elle n'est donc refaite que quand le brouillon, les votes ou le jour changent.
    private Label? _energyWarning;
    private string _impactKey = "";
    private EnergyLawImpact? _impact;

    public LawCommissionPage(GameView view, PlayerDesk desk)
    {
        _view = view;
        _desk = desk;
        AddThemeConstantOverride("separation", 12);
        _schema = new TreeSheet { Build = Build, Describe = Describe };
        AddChild(_schema.Tree);
        AddChild(new VSeparator());

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 8);
        right.AddChild(_schema.Sheet);
        _actions = new VBoxContainer();
        _actions.AddThemeConstantOverride("separation", 6);
        right.AddChild(_actions);
        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _message.AddThemeColorOverride("font_color", UiTheme.Accent);
        right.AddChild(_message);
        AddChild(right);
        // Un bâtiment a pu changer pendant que la page était cachée, le même jour : l'estimation de l'énergie est refaite.
        VisibilityChanged += () => _impactKey = "";
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public LawCommissionPage() { }

    public void Refresh()
    {
        var voted = _view.VotedLawChanges();
        var drafts = _view.LawDrafts();
        if (_schema.Selected is null)
        {
            // Au premier affichage, les votes, les brouillons et les modèles sont déroulés, les domaines repliés.
            _schema.Expand("votes");
            _schema.Expand("brouillons");
            _schema.Expand("modeles");
            _schema.Selected = "modeles";
        }

        // La forme ne doit jamais être vide : TreeSheet part d'une forme vide et ne construirait pas le schéma (sans
        // brouillon ni vote, la page restait blanche).
        _schema.Refresh($"commission|{_view.LawTemplates().Count}|" + string.Join(";", voted.Concat(drafts).Select(d =>
            $"{d.Id}:{d.Voted}:{d.Law.Name}:{string.Join(",", d.Law.Orientations.Select(o => o.Code))}")));
        if (_schema.Selected != _actionsKey)
        {
            _message.Visible = false;
            BuildActions();
        }
        else if (_draftPoles is not null && (_actionsKey ?? "").StartsWith("brouillon:")
            && drafts.FirstOrDefault(d => d.Id == _actionsKey![10..]) is { } draft)
        {
            FillPoles(_draftPoles, draft.Law.Orientations, ref _draftPolesKey);
            ShowEnergyWarning(draft);
        }
    }

    /// <summary>Les logos des pôles, chacun suivi de son code ; son nom au survol. « aucun » sans pôle.</summary>
    private static void FillPoles(HBoxContainer box, IReadOnlyList<Orientation> poles, ref string shownKey)
    {
        var key = string.Join(",", poles.Distinct().Select(p => p.Code));
        if (key == shownKey && box.GetChildCount() > 0)
            return;
        shownKey = key;
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
        if (key.Length == 0)
        {
            var none = UiTheme.Caption("aucun");
            box.AddChild(none);
            return;
        }
        foreach (var pole in poles.Distinct())
        {
            var tooltip = $"{pole.Code} : pôle {WorldText.PoleName(pole)}";
            if (IconRegistry.GetPoleIcon(pole, 16) is { } icon)
                box.AddChild(new TextureRect
                {
                    Texture = icon,
                    CustomMinimumSize = icon.GetSize(),
                    StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    TooltipText = tooltip,
                    MouseFilter = MouseFilterEnum.Pass,
                });
            box.AddChild(new Label { Text = pole.Code, TooltipText = tooltip, MouseFilter = MouseFilterEnum.Pass });
        }
    }

    /// <summary>Les pôles qu'une brique touche avec cette valeur : selon le sens de l'écart à la valeur héritée.</summary>
    private static IReadOnlyList<Orientation> BrickPoles(BrickDefinition definition, LawSubject subject, double value, double reference) =>
        value == reference ? [] : definition.PolesOf(subject, raise: value > reference);

    private static HBoxContainer PolesBox()
    {
        var box = new HBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        return box;
    }

    // ---- Les décisions -----------------------------------------------------------------------------------------------

    private void BuildActions()
    {
        _actionsKey = _schema.Selected;
        _draftPoles = null;
        _draftPolesKey = "";
        _energyWarning = null;
        _impactKey = "";
        foreach (var child in _actions.GetChildren())
        {
            _actions.RemoveChild(child);
            child.QueueFree();
        }

        var key = _actionsKey ?? "";
        if (key == "vierge")
            BlankActions();
        else if (key.StartsWith("modele:") && _view.LawTemplates().FirstOrDefault(t => t.Id == key[7..]) is { } template)
            TemplateActions(template);
        else if (key.StartsWith("brouillon:") && _view.LawDrafts().FirstOrDefault(d => d.Id == key[10..]) is { } draft)
            DraftActions(draft);
        else if (key.StartsWith("vote:") && _view.VotedLawChanges().Any(v => v.Id == key[5..]))
            _actions.AddChild(ActionButton("Annuler le vote (la légitimité est rendue)", () => Report(_desk.CancelVote(key[5..]), $"brouillon:{key[5..]}")));
        _actions.Visible = _actions.GetChildCount() > 0;
    }

    private void TemplateActions(LawTemplate template)
    {
        _actions.AddChild(new HSeparator());
        var level = LevelMenu(template.Level, null);
        var create = ActionButton("Préparer une loi depuis ce modèle", () =>
        {
            var answer = _desk.DraftFromTemplate(template.Id, level.levelId());
            Report(answer.Message, answer.Id is { } id ? $"brouillon:{id}" : null);
        });
        _actions.AddChild(create);
    }

    /// <summary>Éditeur libre : le nom, le domaine et le niveau d'une loi vierge, puis le bouton qui crée son brouillon.</summary>
    private void BlankActions()
    {
        _actions.AddChild(new HSeparator());
        var name = NameField("Nouvelle loi", null);
        var domains = _view.LawDomains();
        var domain = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, FitToLongestItem = false };
        foreach (var d in domains)
            domain.AddItem(d.Regalian ? $"{d.Name} (régalien)" : d.Name);
        _actions.AddChild(Labeled("Domaine", domain));
        var level = LevelMenu(_view.StructureTree().FirstOrDefault()?.Id ?? "", null);
        _actions.AddChild(ActionButton("Préparer la loi", () =>
        {
            if (domain.Selected < 0 || level.levelId() is not { } levelId)
                return;
            var answer = _desk.DraftBlank(name.Text, domains[domain.Selected].Id, levelId);
            Report(answer.Message, answer.Id is { } id ? $"brouillon:{id}" : null);
        }));
    }

    private void DraftActions(LawDraftView draft)
    {
        _actions.AddChild(new HSeparator());

        // Les pôles que la loi modifie, selon ses curseurs : ils changent quand on en bouge un.
        var polesRow = new HBoxContainer();
        polesRow.AddThemeConstantOverride("separation", 8);
        polesRow.AddChild(new Label
        {
            Text = "Pôles modifiés",
            CustomMinimumSize = new Vector2(90, 0),
            TooltipText = "Les pôles que cette loi favorise : ceux de chaque brique dans le sens où son curseur s'écarte de la valeur héritée.",
            MouseFilter = MouseFilterEnum.Pass,
        });
        _draftPoles = PolesBox();
        FillPoles(_draftPoles, draft.Law.Orientations, ref _draftPolesKey);
        polesRow.AddChild(_draftPoles);
        _actions.AddChild(polesRow);

        if (draft.Kind != LawChangeKind.Repeal)
            NameField(draft.Law.Name, text => _desk.RenameDraft(draft.Id, text));
        if (draft.Kind == LawChangeKind.Enact)
            LevelMenu(draft.Law.StructureId, id => Show(_desk.SetDraftLevel(draft.Id, id)));

        if (draft.Kind != LawChangeKind.Repeal)
        {
            var bricks = _view.LawBricks();
            var index = 0;
            foreach (var brick in draft.Law.Bricks ?? [])
            {
                if (bricks.FirstOrDefault(b => b.Id == brick.Id) is { } definition)
                    BrickEditor(draft.Id, index, brick, definition);
                index++;
            }
            AddBrickRow(draft, bricks);
        }

        _energyWarning = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _energyWarning.AddThemeColorOverride("font_color", UiTheme.Danger);
        _actions.AddChild(_energyWarning);
        ShowEnergyWarning(draft);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        // Avant de voter : le jeu prévient si la loi trahit La Promesse, sans jamais l'interdire (décidé le 21 novembre 2026).
        row.AddChild(ActionButton($"Voter (en vigueur {_desk.NextEnactmentDay()})", () =>
            PromiseWarning.Check(this, _view.PromiseBreachesOfDraft(draft.Id), "Voter", "voter cette loi", () =>
            {
                var message = _desk.Vote(draft.Id);
                Report(message, _view.VotedLawChanges().Any(v => v.Id == draft.Id) ? $"vote:{draft.Id}" : _schema.Selected);
            })));
        row.AddChild(ActionButton("Abandonner cette loi", () => Report(_desk.DeleteDraft(draft.Id), "brouillons")));
        _actions.AddChild(row);
    }

    /// <summary>Ce que le brouillon changerait à l'énergie, d'après le moteur ; null pour une loi d'un autre domaine.</summary>
    private EnergyLawImpact? ImpactOf(LawDraftView draft)
    {
        if (draft.Voted || draft.Law.Domain != EnergyLawText.Domain)
            return null;
        var bricks = string.Join(",", (draft.Law.Bricks ?? []).Select(b => $"{b.Id}/{SheetText.Subject(b.Subject)}/{b.Value}/{b.Locked}"));
        var key = $"{_view.Today}|{draft.Id}|{draft.Law.StructureId}|{bricks}|{string.Join(",", _view.VotedLawChanges().Select(v => v.Id))}";
        if (key != _impactKey)
        {
            _impactKey = key;
            _impact = EnergyLawText.Own(_view.EnergyImpactOf(draft.Id), draft.Kind, draft.Law.Bricks ?? [], _view.LawBricks());
        }
        return _impact;
    }

    private void ShowEnergyWarning(LawDraftView draft)
    {
        if (_energyWarning is null)
            return;
        var warnings = ImpactOf(draft) is { } impact ? EnergyLawText.Warnings(impact) : [];
        _energyWarning.Text = string.Join("\n", warnings.Select(w => $"⚠ {w}"));
        _energyWarning.Visible = warnings.Count > 0;
    }

    /// <summary>La partie « Effet sur l'énergie » de la fiche d'un brouillon ; l'alerte est au-dessus de « Voter ».</summary>
    private string DescribeEnergy(LawDraftView draft, IReadOnlyList<BrickDefinition> bricks)
    {
        if (ImpactOf(draft) is not { } impact)
            return "";
        var payer = _view.CommuneNames().Any(c => c.Id == draft.Law.StructureId) ? $"la caisse de {draft.Law.StructureName}" : "le trésor de l'État";
        var text = new StringBuilder(SheetText.Section("Effet sur l'énergie"));
        foreach (var fuel in impact.Fuels)
            text.AppendLine(SheetText.Escape(EnergyLawText.Fuel(fuel)));
        var water = EnergyLawText.FreeWater(impact, payer);
        if (water is not null)
            text.AppendLine(SheetText.Escape(water));
        if (impact.Fuels.Count == 0 && water is null)
            text.AppendLine(SheetText.Muted("Ni les besoins de combustible ni le coût de l'eau ne changent."));
        var bans = draft.Kind != LawChangeKind.Repeal && EnergyLawText.BansFuel(draft.Law.Bricks ?? [], bricks);
        foreach (var note in EnergyLawText.Notes(impact, bans))
            text.AppendLine(SheetText.Muted(SheetText.Escape(note)));
        if (_view.VotedLawChanges().Any(v => v.Law.Domain == EnergyLawText.Domain))
            text.AppendLine(SheetText.Muted("Avec les lois sur l'énergie déjà votées ce mois-ci."));
        return text.ToString();
    }

    /// <summary>Le menu des briques du domaine de la loi et le bouton qui en ajoute une (trois au plus).</summary>
    private void AddBrickRow(LawDraftView draft, IReadOnlyList<BrickDefinition> bricks)
    {
        var inDomain = bricks.Where(b => b.Domain == draft.Law.Domain).ToList();
        var full = (draft.Law.Bricks?.Count ?? 0) >= LawCatalogue.MaxBricksPerLaw;
        var menu = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, FitToLongestItem = false, Disabled = full };
        // Chaque brique avec les logos de tous les pôles qu'elle peut toucher, en hausse ou en baisse.
        foreach (var brick in inDomain)
        {
            var poles = brick.Poles.SelectMany(p => p.Raise.Concat(p.Lower)).Distinct().ToList();
            if (poles.Count > 0 && IconRegistry.GetPolesIcon(poles, 14) is { } icon)
                menu.AddIconItem(icon, brick.Name);
            else
                menu.AddItem(brick.Name);
        }
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(menu);

        // Sous le menu : les pôles que la brique choisie favorise selon le sens du curseur.
        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 8);
        var raiseLabel = new Label { MouseFilter = MouseFilterEnum.Pass };
        var raisePoles = PolesBox();
        var lowerLabel = new Label { MouseFilter = MouseFilterEnum.Pass };
        var lowerPoles = PolesBox();
        sides.AddChild(raiseLabel);
        sides.AddChild(raisePoles);
        sides.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0) });
        sides.AddChild(lowerLabel);
        sides.AddChild(lowerPoles);
        var raiseKey = "";
        var lowerKey = "";
        void ShowSides(int index)
        {
            sides.Visible = index >= 0 && index < inDomain.Count;
            if (!sides.Visible)
                return;
            var brick = inDomain[index];
            var permission = brick.Family == BrickFamily.Permission;
            raiseLabel.Text = permission ? "Autoriser :" : "En hausse :";
            lowerLabel.Text = permission ? "Interdire :" : "En baisse :";
            raiseLabel.TooltipText = lowerLabel.TooltipText =
                "Les pôles que la brique favorise quand son curseur s'écarte de la valeur héritée dans ce sens "
                + "(pour la règle générale ; un sujet peut avoir ses propres pôles).";
            var general = brick.Poles.FirstOrDefault(p => p.Subject is null) ?? brick.Poles.FirstOrDefault();
            FillPoles(raisePoles, general?.Raise ?? [], ref raiseKey);
            FillPoles(lowerPoles, general?.Lower ?? [], ref lowerKey);
        }
        menu.ItemSelected += i => ShowSides((int)i);
        ShowSides(menu.Selected);
        var add = ActionButton(full ? $"{LawCatalogue.MaxBricksPerLaw} briques au plus" : "Ajouter la brique", () =>
        {
            if (menu.Selected >= 0)
                Report(_desk.AddDraftBrick(draft.Id, inDomain[menu.Selected].Id), _schema.Selected);
        });
        add.Disabled = full || inDomain.Count == 0;
        row.AddChild(add);
        _actions.AddChild(row);
        _actions.AddChild(sides);
        if (full)
            sides.Visible = false;
    }

    /// <summary>
    /// Une brique d'un brouillon : son nom, le menu de son sujet et le bouton pour la retirer ; puis son curseur (ou la
    /// case « autorisé » d'une autorisation) et sa case « verrouillée ».
    /// </summary>
    private void BrickEditor(string draftId, int index, BrickView brick, BrickDefinition definition)
    {
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        header.AddChild(new Label { Text = definition.Name, CustomMinimumSize = new Vector2(180, 0), TooltipText = definition.Description ?? "", MouseFilter = MouseFilterEnum.Pass });
        // Les pôles que cette brique touche avec son curseur actuel.
        var brickPoles = PolesBox();
        var brickPolesKey = "";
        FillPoles(brickPoles, BrickPoles(definition, brick.Subject, brick.Value, brick.Reference), ref brickPolesKey);
        header.AddChild(brickPoles);
        var choices = _desk.SubjectChoices(definition.Id);
        var subject = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, FitToLongestItem = false };
        foreach (var choice in choices)
            subject.AddItem(choice.Label);
        var current = choices.ToList().FindIndex(c => c.Subject == brick.Subject);
        if (current < 0)
        {
            // Un sujet de modèle qui regroupe plusieurs valeurs (« carriere,mine ») : gardé tel quel, en tête du menu.
            subject.AddItem(SheetText.Subject(brick.Subject));
            current = choices.Count;
        }
        subject.Select(current);
        subject.ItemSelected += i =>
        {
            if (i < choices.Count)
                Report(_desk.SetDraftBrickSubject(draftId, index, choices[(int)i].Subject), _schema.Selected);
        };
        header.AddChild(subject);
        header.AddChild(ActionButton("Retirer", () => Report(_desk.RemoveDraftBrick(draftId, index), _schema.Selected)));
        _actions.AddChild(header);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        if (definition.Middle is not null)
        {
            // Trois positions et rien entre elles (« interdit », « à éviter », « autorisé »).
            var group = new ButtonGroup();
            foreach (var (label, position) in EnergyLawText.Positions(definition))
            {
                var choice = new Button
                {
                    Text = label, ToggleMode = true, ButtonGroup = group, ButtonPressed = brick.Value == position, FocusMode = FocusModeEnum.None,
                };
                choice.Pressed += () =>
                {
                    Show(_desk.SetDraftBrick(draftId, index, position));
                    FillPoles(brickPoles, BrickPoles(definition, brick.Subject, position, brick.Reference), ref brickPolesKey);
                };
                row.AddChild(choice);
            }
        }
        else if (definition.Family == BrickFamily.Permission)
        {
            var allowed = new CheckBox { Text = "autorisé", ButtonPressed = brick.Value >= 0.5, FocusMode = FocusModeEnum.None };
            allowed.Toggled += on =>
            {
                Show(_desk.SetDraftBrick(draftId, index, on ? 1 : 0));
                FillPoles(brickPoles, BrickPoles(definition, brick.Subject, on ? 1 : 0, brick.Reference), ref brickPolesKey);
            };
            row.AddChild(allowed);
        }
        else
        {
            var value = new Label { CustomMinimumSize = new Vector2(70, 0), Text = EnergyLawText.Value(definition, brick.Value) };
            var slider = new HSlider
            {
                MinValue = definition.Min,
                MaxValue = definition.Max,
                // Une graduation au centième de l'écart entre les bornes : un réglage d'affichage, pas une règle.
                Step = (definition.Max - definition.Min) / 100,
                Value = brick.Value,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.None,
            };
            slider.ValueChanged += v =>
            {
                value.Text = EnergyLawText.Value(definition, v);
                Show(_desk.SetDraftBrick(draftId, index, v));
                FillPoles(brickPoles, BrickPoles(definition, brick.Subject, v, brick.Reference), ref brickPolesKey);
            };
            row.AddChild(slider);
            row.AddChild(value);
        }

        var locked = new CheckBox
        {
            Text = "verrouillée",
            ButtonPressed = brick.Locked,
            FocusMode = FocusModeEnum.None,
            TooltipText = "Verrouillée, la brique ne peut plus être changée par les niveaux en dessous.",
        };
        locked.Toggled += on => Show(_desk.SetDraftBrickLocked(draftId, index, on));
        row.AddChild(locked);
        _actions.AddChild(row);
    }

    /// <summary>
    /// Le menu du niveau d'une loi : l'État, les préfectures et les communes, en retrait sous ce qui les contient.
    /// Renvoie de quoi lire le niveau choisi.
    /// </summary>
    private (OptionButton menu, System.Func<string?> levelId) LevelMenu(string selected, System.Action<string>? changed)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = "Niveau", CustomMinimumSize = new Vector2(90, 0) });
        var menu = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, FitToLongestItem = false };
        var ids = new List<string>();
        foreach (var (node, depth) in Levels(_view.StructureTree(), 0))
        {
            menu.AddItem($"{new string(' ', depth * 4)}{node.Name}");
            ids.Add(node.Id);
        }
        menu.Select(System.Math.Max(0, ids.IndexOf(selected)));
        if (changed is not null)
            menu.ItemSelected += i => changed(ids[(int)i]);
        row.AddChild(menu);
        _actions.AddChild(row);
        return (menu, () => menu.Selected >= 0 && menu.Selected < ids.Count ? ids[menu.Selected] : null);
    }

    /// <summary>Le champ du nom d'une loi ; le changement est pris à Entrée ou quand on quitte le champ.</summary>
    private LineEdit NameField(string name, System.Action<string>? changed)
    {
        var field = new LineEdit { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        // Le nom est pris à chaque lettre (un nom vide est ignoré) : rien ne se perd si on clique ailleurs.
        if (changed is not null)
            field.TextChanged += text =>
            {
                if (!string.IsNullOrWhiteSpace(text))
                    changed(text);
            };
        _actions.AddChild(Labeled("Nom", field));
        return field;
    }

    private static HBoxContainer Labeled(string label, Control control)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(90, 0) });
        row.AddChild(control);
        return row;
    }

    private static IEnumerable<(StructureNode Node, int Depth)> Levels(IEnumerable<StructureNode> nodes, int depth) =>
        nodes.Where(n => n.Kind is StructureNodeKind.State or StructureNodeKind.Prefecture or StructureNodeKind.Commune)
            .SelectMany(n => Levels(n.Children, depth + 1).Prepend((n, depth)));

    private static Button ActionButton(string text, System.Action pressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>Affiche un message ; un message vide (un réglage réussi) n'efface pas le précédent.</summary>
    private void Show(string message)
    {
        if (message.Length == 0)
            return;
        _message.Text = message;
        _message.Visible = true;
    }

    /// <summary>Affiche le résultat d'une décision et choisit ce qu'elle a créé ou déplacé (un brouillon, un vote).</summary>
    private void Report(string message, string? select)
    {
        // Après le signal du bouton : les décisions refaites retirent ce bouton de la page.
        Callable.From(() =>
        {
            if (select is not null)
            {
                _schema.Expand("votes");
                _schema.Expand("brouillons");
                _schema.Selected = select;
            }
            _schema.Invalidate();
            _actionsKey = "\0";
            Refresh();
            Show(message);
        }).CallDeferred();
    }

    private void Build(TreeItem root)
    {
        var lawIcon = IconRegistry.GetMenuIcon("Lois", 18);
        _schema.Item(root, "vierge", "+ Nouvelle loi vierge", UiTheme.Accent, icon: lawIcon);

        var voted = _view.VotedLawChanges();
        var votedItem = _schema.Item(root, "votes", $"Votées, en vigueur le 1er du mois ({voted.Count})", GroupColor, icon: lawIcon);
        foreach (var change in voted)
            AddChange(votedItem, change);

        var drafts = _view.LawDrafts();
        var draftsItem = _schema.Item(root, "brouillons", $"En préparation ({drafts.Count})", GroupColor, icon: lawIcon);
        foreach (var draft in drafts)
            AddChange(draftsItem, draft);

        var templates = _view.LawTemplates();
        var templatesItem = _schema.Item(root, "modeles", $"Modèles ({templates.Count})", GroupColor, icon: lawIcon);
        var bricks = _view.LawBricks();
        foreach (var domain in _view.LawDomains())
        {
            var inDomain = templates.Where(t => t.Domain == domain.Id).ToList();
            if (inDomain.Count == 0)
                continue;
            var domainItem = _schema.Item(templatesItem, $"domaine:{domain.Id}", $"{domain.Name} ({inDomain.Count})", muted: true, icon: lawIcon);
            foreach (var template in inDomain)
            {
                var poles = PolesOf(template, bricks);
                var item = _schema.Item(domainItem, $"modele:{template.Id}", template.Name, icon: IconRegistry.GetPolesIcon(poles, 18));
                TreeSheet.PoleTooltip(item, poles);
            }
        }
    }

    private void AddChange(TreeItem parent, LawDraftView change)
    {
        var item = _schema.Item(parent, $"{(change.Voted ? "vote" : "brouillon")}:{change.Id}",
            $"{SheetText.ChangeKind(change.Kind)} : {change.Law.Name}", icon: IconRegistry.GetPolesIcon(change.Law.Orientations, 18));
        TreeSheet.PoleTooltip(item, change.Law.Orientations);
    }

    private string Describe(string key)
    {
        var bricks = _view.LawBricks();
        if (key.StartsWith("vote:") && _view.VotedLawChanges().FirstOrDefault(v => v.Id == key[5..]) is { } voted)
            return DescribeChange(voted, bricks);
        if (key.StartsWith("brouillon:") && _view.LawDrafts().FirstOrDefault(d => d.Id == key[10..]) is { } draft)
            return DescribeChange(draft, bricks);
        if (key.StartsWith("modele:") && _view.LawTemplates().FirstOrDefault(t => t.Id == key[7..]) is { } template)
            return DescribeTemplate(template, bricks);
        if (key.StartsWith("domaine:") && _view.LawDomains().FirstOrDefault(d => d.Id == key[8..]) is { } domain)
            return SheetText.Heading(domain.Name)
                + (domain.Regalian ? "Domaine régalien : du rôle de l'État. Voté plus bas, il coûte deux fois plus cher.\n" : "")
                + SheetText.Muted("Choisissez un modèle pour voir ses briques.");

        return key switch
        {
            "vierge" => SheetText.Heading("Nouvelle loi vierge")
                + "Une loi faite de zéro : son nom, son domaine du droit et son niveau (l'État, une préfecture, une commune). "
                + $"Le brouillon naît sans brique ; ajoutez-en une à {LawCatalogue.MaxBricksPerLaw}, du même domaine, puis "
                + "choisissez pour chacune à qui elle s'applique et réglez son curseur.\n\n"
                + SheetText.Muted("Un domaine régalien voté sous l'État coûte deux fois plus cher."),
            "votes" => SheetText.Heading("Changements votés")
                + "Les lois votées ce mois-ci, déjà payées en légitimité. Elles entrent en vigueur le 1er du mois prochain.",
            "brouillons" => SheetText.Heading("Lois en préparation")
                + "Les lois en préparation dans la commission. Voter un brouillon le paie tout de suite en légitimité ; "
                + "il entre en vigueur le 1er du mois.",
            "modeles" => SheetText.Heading("Modèles")
                + "Des lois déjà remplies, rangées par domaine. Partir d'un modèle crée un brouillon, qu'on vote tel quel "
                + "ou dont on bouge les curseurs.",
            _ => SheetText.Muted("Ce changement n'est plus dans la commission."),
        };
    }

    private string DescribeChange(LawDraftView change, IReadOnlyList<BrickDefinition> bricks)
    {
        var text = new StringBuilder(CivilCodePage.DescribeLaw(change.Law, bricks, $"{SheetText.ChangeKind(change.Kind)} : {change.Law.Name}"));
        text.Append(DescribeEnergy(change, bricks));
        text.Append(change.Voted
            ? SheetText.Section("Payé en légitimité", $"{LawHints.Paid} {LawHints.Cost()}")
            : SheetText.Section("Coût s'il était voté maintenant", LawHints.Cost()));
        text.AppendLine(Cost(change.Cost));
        if (change.Voted)
            text.AppendLine("Entre en vigueur le 1er du mois.");
        return text.ToString();
    }

    private string DescribeTemplate(LawTemplate template, IReadOnlyList<BrickDefinition> bricks)
    {
        var text = new StringBuilder(SheetText.Heading($"Modèle : {template.Name}"));
        text.AppendLine(SheetText.Chips(PolesOf(template, bricks)));
        if (_view.LawDomains().FirstOrDefault(d => d.Id == template.Domain) is { } domain)
            text.AppendLine($"Domaine : {SheetText.Escape(domain.Name)}{(domain.Regalian ? " " + SheetText.Hint("(régalien)", LawHints.Regalian) : "")}");
        text.AppendLine($"{SheetText.Hint("Niveau par défaut", LawHints.Level + " Il se change avant de créer le brouillon.")} : {SheetText.Escape(LevelName(template.Level))}");
        if (template.Description is { } description)
            text.AppendLine().AppendLine(SheetText.Escape(description));

        text.Append(SheetText.Section("Briques"));
        foreach (var setting in template.Bricks)
        {
            var definition = bricks.FirstOrDefault(b => b.Id == setting.Brick);
            text.AppendLine($"{SheetText.Hint(SheetText.Escape(definition?.Name ?? setting.Brick), definition?.Description ?? setting.Brick)} · "
                + SheetText.Hint(SheetText.Escape(SheetText.Subject(setting.Subject)), LawHints.Subject));
            text.Append($"    {EnergyLawText.Value(definition, setting.Value)}");
            if (definition is not null)
                text.Append(SheetText.Muted($"   (par défaut : {EnergyLawText.Value(definition, definition.Default)})", LawHints.Default));
            text.AppendLine(setting.Locked ? " · " + SheetText.Hint("verrouillée", LawHints.Locked(true)) : "");
        }

        text.Append(SheetText.Section("Coût", LawHints.Cost()));
        text.AppendLine(SheetText.Muted("Il se calcule sur le brouillon, selon le niveau choisi et les lois déjà en vigueur."));
        return text.ToString();
    }

    /// <summary>
    /// Les pôles qu'un modèle favorise : ceux de chaque brique dans le sens où son curseur s'écarte de la valeur par
    /// défaut. Dans une loi votée, l'écart se mesure depuis la valeur héritée, qui peut changer ces pôles.
    /// </summary>
    private static IReadOnlyList<Orientation> PolesOf(LawTemplate template, IReadOnlyList<BrickDefinition> bricks) =>
        template.Bricks
            .Select(s => (Setting: s, Definition: bricks.FirstOrDefault(b => b.Id == s.Brick)))
            .Where(p => p.Definition is not null && p.Setting.Value != Reference(p.Definition))
            .SelectMany(p => p.Definition!.PolesOf(p.Setting.Subject, raise: p.Setting.Value > Reference(p.Definition)))
            .Distinct()
            .ToList();

    // Un modificateur s'écarte de 0 (les modificateurs s'additionnent) ; les autres briques, de leur valeur par défaut.
    private static double Reference(BrickDefinition brick) => brick.Family == BrickFamily.Modifier ? 0 : brick.Default;

    private static string Cost(IReadOnlyDictionary<Orientation, double> cost) =>
        cost.Count == 0
            ? SheetText.Muted("Rien.")
            : string.Join("   ", cost.Select(c => $"{SheetText.Chip(c.Key)} {c.Key.Code} {c.Value:0.#}"));

    private string LevelName(string structureId) =>
        All(_view.StructureTree()).FirstOrDefault(n => n.Id == structureId)?.Name ?? structureId;

    private static IEnumerable<StructureNode> All(IEnumerable<StructureNode> nodes) =>
        nodes.SelectMany(n => All(n.Children).Prepend(n));
}
