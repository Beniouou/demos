# Projet Démos — consignes pour Claude

Jeu solo de construction de nation (Godot .NET 4.7, C#, .NET 10), en français. Le dépôt est `demos/`
(https://github.com/Beniouou/demos, branche `main`). Le README décrit l'organisation ; ce fichier dit comment travailler.

## Façon de travailler avec l'utilisateur

- Tout en **français** : réponses, code (noms de méthodes et classes en anglais, commentaires et textes en français),
  messages de commit.
- **L'utilisateur décide des règles du jeu.** Proposer, expliquer les conséquences, attendre sa validation avant
  de coder une règle nouvelle. Tout chiffre qu'on invente est marqué **« proposition »**.
- La référence des règles est le **document « Projet Démos — Règles du jeu et glossaire »** (Claude Docs, projet
  `47b18403-d084-4409-895c-42a8ad76b73a`), découpé en onglets le 5 décembre 2026. Lire **seulement l'onglet du thème**
  (par recherche), jamais tout le document. Corps de chaque onglet : Socle (boucle de jeu, modificateurs, glossaire,
  architecture) `046a682f-2ba9` ; Scénario `263f73f3-1281` ; Société et politique `c9e73ed3-0ad0` ; Économie
  `4e91d5ae-f566` ; Recherche et carte `02e8cb45-60e1` ; Questions à trancher et réglées `717cb928-0cba` ; Journal des
  décisions `fa44ba42-42e2`. **Ne jamais écrire dans l'onglet « Archive »** (`f081bc6e-8367`, version d'avant le
  découpage). Après chaque décision : l'écrire dans l'onglet de son thème (« (décidé le … ») et sa question dans
  Questions (« À trancher » ou « Réglé »), puis ajouter une ligne en haut du tableau du Journal des décisions.
- **Commit et push uniquement quand l'utilisateur écrit « Commit et push ».** Branche `main`.
- **Une fonction se livre avec son écran** (décidé le 28 décembre 2026) : les thèmes **Fonctionnalités** (tout ce qui n'est pas
  économique : lois, légitimité, population, communes, préfectures, organismes, éducation, journal, alertes) et
  **Économie** font le moteur et la page dans la même conversation. Le thème **Affichage** ne sert que pour ce qui touche
  plusieurs pages à la fois (style général, barre du haut, menus, lenteur, icônes). Pour l'écran, réutiliser l'existant
  (`UiTheme`, `SheetText`, pages voisines) ; proposer d'abord toute nouvelle couleur, tout nouveau style ou toute nouvelle
  forme de page. Fini quand le joueur peut s'en servir : tests verts, `--verifier-pages` passe, le jeu démarre sans erreur.
- **Plusieurs agents travaillent en même temps** dans ce dossier. Ne jamais faire `git add -A` : ajouter seulement ses
  propres fichiers, et ne pas modifier les fichiers d'un autre chantier sans accord. Une seule session à la fois sur les
  fichiers communs de l'interface (`MainMenu`, `TopBar`, `UiTheme`, `PlayerDesk`) : regarder `git status` avant d'y toucher.
- Après un changement d'économie, **vérifier par la simulation** (voir plus bas) et montrer les chiffres avant de
  conclure. Dire honnêtement ce qui empire.

## Environnement (Windows)

- `dotnet` n'est pas dans le PATH des shells Bash : `export PATH="/c/Program Files/dotnet:$PATH"`. Ajouter
  `-nodeReuse:false` aux builds et rediriger l'entrée (`< /dev/null`), sinon la commande peut rester bloquée.
- Godot console : `C:\Users\garyv\Downloads\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe`.
  Vérifier que le jeu démarre : depuis `game/`, `--headless --path . --quit-after 300` (aucune ligne « error »).
- Pas de Python sur la machine. Pour éditer, préférer l'outil Edit ; avec `perl -0pi`, éviter `|` comme délimiteur.
- Les fichiers `.bat` doivent rester en **ASCII** (pas d'accents) : avec `chcp 65001`, les lignes accentuées cassent
  la lecture du fichier. Fins de ligne CRLF.

## Commandes

| But | Commande (depuis `demos/`) |
| --- | --- |
| Tests | `dotnet test tests/Demos.Tests` |
| Compiler le jeu | `dotnet build game` |
| Lancer le jeu | `lancer-jeu.bat` |
| Tableur depuis le jeu | `generer-equilibrage.bat` (ou `dotnet run --project tools/Demos.Equilibrage -- generer`) |
| Tableur vers le jeu | `appliquer-equilibrage.bat` (`-- appliquer`) |
| Simulation et rapport | `simuler.bat [années] [commune]` (`commune=150` : à 150 km à l'ouest ; la carte fait 360 km ; `colons` : la capitale associée envoie ses volontaires) (`-- simuler`) |
| Simulation du départ d'exil | `dotnet run --project tools/Demos.Equilibrage -- exil [années]` (console, un relevé par mois) |
| Éditeur de contenu | `editeur.bat` (fenêtre Windows, `tools/Demos.Editeur`) |
| Carte des chaînes, éditeur (jeu et plan) | `chaines.bat` (tourne depuis une copie de l'outil dans %TEMP%demos-carte-chaines, pour ne rien verrouiller ; s'il est déjà ouvert, montre seulement la page ; `-- chaines editer` : serveur local http://localhost:5178/, `sans-navigateur` pour ne pas ouvrir le navigateur ; `-- chaines` seul : écrit `carte des chaines.html`, en lecture, à côté du dossier `demos/` ; plan dans `tools/Demos.Equilibrage/Chaines/plan-chaines.json`) |
| Éditeur de carte | `carte.bat` (fenêtre Windows, `tools/Demos.Carte`) |
| Gestionnaire d'icônes | `icones.bat` (fenêtre application 74 logos, `galerie-icones.html` ; `remplacer.bat` pour remplacement direct) |
| Test auto de la carte | `dotnet run --project tools/Demos.Carte -- --test-sliders` |
| Mesure de l'éditeur par taille de carte | `dotnet run --project tools/Demos.Carte -- --mesurer-tailles [dossier]` (temps de chaque étape ; avec un dossier, y enregistre l'île du petit continent pour l'essayer dans le jeu) |
| Relief d'une carte (images) | `dotnet run --project tools/Demos.Carte -- --relief [carte]` (la carte par défaut sans nom ; l'éditeur le refait à chaque enregistrement) |
| Petites images de la carte | `dotnet run --project tools/Demos.Carte -- --images` (dessine celles qui manquent dans `game/assets/carte/` ; `--forcer` les redessine toutes) |


Le tableur (`equilibrage demos.xlsx`) et le rapport (`rapport simulation.html`) sont **à côté** du dossier `demos/`,
hors du dépôt. **Référence actuelle** (`simuler`, 3 ans, bac à sable, usure des terres, 28 décembre 2026) : trésor
**119 068** la 3e année (98 170 la 1re, 116 799 la 2e), **5 318** habitants ; avec une deuxième commune **117 960**
(5 307 habitants). Après un changement d'économie, comparer à ces chiffres et mettre la référence à jour ici ; l'ancienne
va dans `docs/notes-techniques.md` (« Historique des références de simulation »).

## Code et données : règles à respecter

- Dossiers : `src/Demos.Domain` (règles, **ne référence rien**), `src/Demos.Application` (`Simulation`, `World`,
  `GameView`, `PrototypeScenario`, ports), `src/Demos.Infrastructure` (`JsonContentSource`), `game/` (Godot),
  `tools/` (`Demos.Equilibrage`, `Demos.Editeur`, `Demos.Carte`, `Demos.Icones`), `tests/Demos.Tests` (xUnit).
- L'interface lit la partie par `GameView` (copies seulement) et agit par `PlayerDesk` (`game/scripts`), qui appelle
  `Simulation`. Une page par fichier (`*Page.cs`), textes dans les `*Text.cs`, styles dans `UiTheme.cs`.
- Contenu dans `game/data/` : `products.json`, `buildings.json`, `besoins.json`, `equilibrage.json` (`BalanceSettings`,
  lu par `Balance.Current`), `partie-depart.json`, `partie-exil.json`, `lois.json`, `promesses.json`, `engagements.json`,
  `grand-oeuvre.json`, `cartes/<nom>/` (carte par défaut dans `cartes/carte-par-defaut.txt`).
- **Ne pas coder de réglage en dur** : un chiffre d'équilibrage va dans `BalanceSettings` et `equilibrage.json`, et
  dans la feuille Constantes du tableur (clé dans `AppliedConstants`, ligne dans `WriteConstants`, chemin JSON dans
  `BalanceApplier.Constants`). Les formules du tableur doivent suivre le jeu : la colonne « Écart » de la feuille
  Produits doit rester à 0 après `generer`.
- Les fichiers JSON sont écrits par `JsonFormat` (une ligne par élément) : garder ce format si on les modifie à la main.
- Les tests qui changent `Balance.Current` (réglages globaux) vont dans la collection `GlobalBalanceCollection`,
  qui tourne seule.
- Pôles (`Orientation.Code`) : EG, SE, PO, EC, **CO** (collectiviste, ancien PR), LI. Chaque brique de loi ne touche
  qu'un seul axe (test `Chaque_brique_de_loi_ne_touche_qu_un_seul_axe`).
- Distances en **km** dans les règles et les réglages ; une unité de carte = 100 m (`Map/MapScale.cs`). Ne plus
  écrire « lieue ».
- Carte : toute modification de la carte ou du relief dans l'éditeur passe par `SetMap` (ou `NotifyReliefChanged`).
  Le chantier de la carte se coordonne avec l'agent Gemini dans `coordination-carte.md` (à côté du dépôt, règles dans
  `GEMINI.md`).

## État du projet (résumé au 28 décembre 2026)

Détail de chaque point, avec les classes et les réglages : `docs/notes-techniques.md`, à lire **par section** (recherche),
jamais en entier. Suivi par thème et points en attente : document Claude Docs « Demos — Suivi du projet »
(https://claude.ai/artifact/Ah14dNu9oSc5zyj5kvreuQ).

- **Thème et Promesse** (codé) : exil, La Promesse (1 à 3 axes, engagements, jauge, trahisons, rupture, refondation),
  début de partie (assistant, lois de l'An I, serment signé), départ d'exil (`partie-exil.json`). Bâtiments
  d'extraction à 3 km au moins de toute commune et de tout autre bâtiment (décidé le 8 décembre 2026 ;
  `ExtractionMinDistance`) : la ferme et le camp forestier du départ d'exil ne sont plus cachés sous le camp. Décidé mais **pas
  codé** : tension révolutionnaire par paliers (la révolution suit l'ancienne règle), jauge Autorité, état d'exception
  (attend les crises : `prompts/prompt-crises-evenements.md`).
- **Trois actes et Grand Œuvre** (codé le 30 novembre 2026) : sortie de l'exil, Athanor et pensée, questions et
  épreuves, choix de l'Œuvre, chantier, renoncement, épilogue. Ne tourne qu'après `Simulation.LoadActs` (les
  simulations d'équilibrage ne la chargent pas). Pas codé : conditions sociales et ombres des Œuvres, produits des
  étapes 2 et 3.
- **Économie** (codé) : marchés par commune, chaînes par étapes de la journée, lignes d'approvisionnement, transport
  entre communes (durée, capacité), objets durables et outils, stocks, entreprises d'État, privées et SCOP, budget de
  l'État, allocation chômage, loyers publics. Codé le 8 décembre 2026 : aide aux communes pauvres (dotation de projet
  plafonnée pour un chantier communal, rallonge de dotation sur le poste Rallonges, prêt aux communes par la loi
  « Prêts aux communes » au pôle LI ; `Simulation.Aid.cs`, `CommuneAid`) et accords entre communes sur le stock
  communal (prix du marché LI, coûtant CO, don EG, légitimité payée à la signature ; `CommuneAccords`,
  `Simulation.Accords.cs`, Communes → Transport). Questions ouvertes : prix dynamiques (`SetPrice` volontairement non
  branché), usage du trésor, coût du transport. Corrigé le 22 décembre 2026 : écart de stock entre le volet « Ressources »
  de la barre du haut et Économie → Statistiques, dont le tableau donnait le stock au 1er du mois ; il garde les flux du
  mois fini mais montre le stock, l'en-route et le prix du jour (`ProductFigures.ForTable`) ; tests
  `ResourceReadingsTests` (les lectures de stock de `GameView` concordent) et `ProductionStatsTableTests`.
  Codé le 27 décembre 2026 (préfectures) : une préfecture ne soulage l'État que selon les postes pourvus à son siège (population et bâtiments) ; caisse
  propre (poste Préfectures du budget, 2 ¤ par habitant et par an, proposition), routes entre ses communes et dotation de
  projet payées par elle (`Simulation.Prefectures.cs`, `World.PrefectureFundOf`) ; sortie d'exil avec sièges bâtis.
  Affichage codé le 27 décembre 2026 : poste « Préfectures » au Budget, caisse et siège dans la fiche, payeur de la dotation dans Construire.
  Codé le 27 décembre 2026 (organismes, étape 1 : énergie) : le joueur crée un organisme, y met des bâtiments publics, fixe
  objectif, budget et règles ; il décide seul du reste chaque mois (`Simulation.Organizations*.cs`, `World.Organizations`).
  Menu Organisme **codé le 27 décembre 2026** (`OrganizationPage`, Politique → Organisme ; demandes au moteur dans `notes/note-interface-organismes.md`).
  Codé le 27 décembre 2026 (lois sur l'énergie) : chauffage au charbon ou au bois (autorisé, à éviter, interdit), eau
  gratuite de 0 à 100 %, logements servis d'abord.
  Affichage codé le 27 décembre 2026 (`EnergyLawText` : trois positions, alerte avant le vote, loi nommée dans les fiches).
  Codé le 27 décembre 2026 (éducation) : le personnel d'une école ouvre ses places (`World.SchoolStaffingOf`), points gardés 2 ans au plus,
  organisme `OrganizationDomain.Education` (`Simulation.Organizations.Education.cs`) ; écran codé le même jour (`OrganizationPage`, domaine au choix).
  Chaque organisme choisit le combustible de ses bâtiments (`OrganizationSettings.Heating`, `ChooseFuels`) ; réglage « Chauffage » affiché pour l'éducation le 28 décembre 2026 (`OrganizationPage`).
  Santé et centrales électriques attendent une règle.
  Fonder une commune, décidé et codé le 28 décembre 2026 : l'État paie tout par défaut (dotation au poste Investissements, matériaux de son stock puis achetés
  au poste Chantiers dans les communes qui échangent ou associées) ; des communes associées, au choix, apportent de l'argent (25 % de leur caisse au plus,
  `foundingPartnerMaxShare`, proposition), des matériaux de leur réserve et des sans-emploi du pôle de la charte, qui arrivent à la fin du camp de base (300 au plus).
  Loi d'extension et défrichement lus au niveau de l'État. `Simulation.Founding.cs` (`TryFoundCommune`, `FoundingProblem` : la raison d'un refus, pour la règle et
  l'écran), `Settlement`, page Création d'entité politique ; tests `FoundingProblemTests`. Poste Investissements gardé à 50 000 par an (décidé). Constaté : sans rien y bâtir, la commune neuve a sa caisse vide en 2 à 5 mois.
  Décidé et codé le 28 décembre 2026 (moteur et écran) : usure des forêts et des terres fertiles selon leur occupation (3 points par an au plus, plancher 50 %),
  action « Régénérer une terre » (10 points EC, à crédit jusqu'à −100, + 20 points en 2 ans) ; propositions. État gardé par carrés de 1 km (`LandLedger`, `World.LandStateOf`),
  lu par toute la production ; `Simulation.Land.cs` (`RegenerateLand`, `LandRegenerationProblem`), fiche dans Unités de production, noms de la carte, alerte « Terres usées ».
  Décidé et codé le 27 décembre 2026 (moteur, puis interface le même jour : Économie → Service commun, `CommonServicePage`) : le Service commun (travail nécessaire et suffisant). Par une loi, les travailleurs du
  public et les sans-emploi de tous les rangs se partagent le travail public et reçoivent biens et services gratuits, à la place du salaire et de
  l'allocation, la même part pour tous (besoins d'un ouvrier), logements publics gratuits et prioritaires pour eux ; l'État produit selon
  les besoins, plus un surplus choisi par le joueur (0 à 50 %, proposition), et achète le reste ; les SCOP et le privé gardent le marché.
  Briques « Service commun » (CO contre LI) et « Distribution gratuite » (EG contre SE). Un membre n'est pas compté comme chômeur ; en cas de manque,
  partage au prorata, nourriture d'abord. La commune paie les achats, le trésor complète si l'État a voté la loi.
  Simulé sur 3 ans : pas de famine, mais avec le pain acheté l'État n'a plus de réserve ; avec le pain public, des logements manquent. Détail : document des règles (Économie, « Service commun »).
- **Chaînes de haut niveau** : plan et validation dans la carte des chaînes (`chaines.bat`, `ChainServer`), lot 1
  passé au jeu le 1er décembre 2026. Pas encore : créer un bâtiment dans le jeu depuis la carte, modifier un produit.
- **Lois et politique** (codé) : lois à briques, commission des lois, légitimité par pôle (vote à crédit, usure),
  communes et préfectures, expansion par la loi. Les impôts ne se changent que par une loi.
- **Carte** (codé) : carte vectorielle 360 × 225 km, éditeur (`tools/Demos.Carte`), plusieurs cartes, terres d'exil
  avec verdict, sentiers nés du trafic et routes construites par le joueur (5 décembre 2026), bâtiments d'extraction
  posés et déplaçables. Pas codé : tirage de la terre d'exil dans le jeu, transport fluvial, chargements dessinés sur
  la carte, autoroutes et voies ferrées.
- **Interface** (codé) : écran Nouvelle partie, menus Carte, Lois, Structure, Population, Communes, Recherche,
  Économie, La Promesse, Grand Œuvre, Aide. À venir : recrutement des personnages ; icônes du menu
  La Promesse et de la faculté. Codé le 8 décembre 2026 : affichage des ressources (barre du haut avec trésor de
  l'État et caisse de la commune choisie ; bouton « Ressources » qui déroule au clic les stocks en colonnes État /
  Commune / Privé et SCOP, `ResourcesPopup`) et stocks communaux (`Structure.StateOwned`, `PublicOwnership`,
  `Simulation.Ownership.cs`) : bâtiments publics communaux par défaut, propriétaire choisi à la construction, passage
  à l'État payé en légitimité CO comme un rachat de nationalisation (retour gratuit) ; le propriétaire paie salaires et
  chantiers et touche les ventes ; l'État achète au prix du marché au stock de la commune ce qui lui manque. Reste :
  couleurs du propriétaire sur la carte et dans les listes (tout bâtiment public y est encore à l'État). Codé le
  16 décembre 2026 (Socle, « Retour au joueur ») : journal daté des événements (menu « Journal » de la colonne de gauche depuis le
  17 décembre 2026, `EventJournal`, `JournalPage`) et notifications pour les plus importants et pour le résultat des actions
  (`NotificationStack`) ; plus de barre du bas ni de bouton « Camp de base » (la touche C reste) ; chantier lancé noté au
  journal, chantier suivi sur la carte (jours restants, arc de progression, bâtiment qui pulse à la fin,
  `MapCanvas.Pulse.cs`) ; notification de fin de mois sans pause ; pause et fenêtre « Bilan de l'an N » au 1er janvier
  (`YearReviewDialog`, `PeriodSnapshot`, `Main.Review.cs`). Lecture de la nation (Socle, ordre décidé le 16 décembre
  2026 après une analyse de Paradox, Total War, Civilization, Democracy… : https://claude.ai/artifact/GuTwZJwV1zFHbtPdDJETmX),
  **codé le 16 décembre 2026** : tendance sur 30 jours de chaque chiffre de la barre du haut (flèche, écart au survol,
  `TrendHistory`, `TrendText` ; habitants ajoutés ; la barre demande 1 527 px) et détail des entrées et sorties du trésor
  au survol (`TreasuryLedger`/`LedgerTreasury` dans `Demos.Application`, `GameView.TreasuryFlows`, sans effet sur la
  partie) ; alertes (faim sous 80 %, caisse de commune à zéro, ligne bloquée, pôle en dette, jauge sous le seuil) et liste
  du suivi réunies le 17 décembre 2026 en un panneau à onglets en haut à droite de la carte (`TrackerPanel`, état dans
  `TrackerTabs`) : « Alertes » (petits logos de chaque sorte avec leur nombre, `AlertBadges`, onglet absent sans alerte,
  chaque cas avec « Voir ») et « Suivi », bouton ▴ / ▾, contenu qui se déroule dessous, visible aussi menu ouvert ; carte à
  320 px au moins et barre des modes qui passe à la ligne, pour que le menu Communes tienne en 1 600 px ; coin de la carte
  sans recouvrement (`OverlayLayout`, nom de la caisse coupé en « … » pour que la barre du haut tienne dans la fenêtre,
  panneau arrêté au-dessus des notifications ; tests `OverlayLayoutTests`, `TrackerTabsTests` ; essais `--essai-suivi`
  et `--verifier-coin`) ;
  modes de carte à un clic (`MapModeBar`, `MapModeLayer` : chômage, besoins, légitimité produite, propriétaire) ; calcul
  dans `NationStatus`, textes dans `StatusText`. Fin de l'étape 1, **codée le 17 décembre 2026** : Aide → Glossaire
  (`GlossaryText`, `GlossaryPage` ; mots liés dans les fiches par `SheetText.Section(…, glossaryId)` ou
  `GlossaryText.Link`, clic → `HintText.GlossaryRequested` → `MainMenu.ShowGlossary` ; définitions ajoutées aux bulles de
  la barre du haut), Journal → Réglage des messages (`MessageSettings` : six catégories, sept avec le bilan du mois depuis le 22 décembre 2026, « Notification + Journal », « Journal
  seulement » ou « Rien », pour la partie ; chaque `JournalEntry` a sa `MessageCategory`), Population → Comparatif des
  communes (`CommuneComparison`, `CommuneComparisonPage`, `ComparisonText`) et communes épinglées (`CommunePins`, en tête du
  comparatif et dans l'onglet « Suivi ») ; pas de mode trafic pour l'instant (décidé le 17 décembre 2026). Étape 2,
  **codée le 17 décembre 2026** : Schéma de la nation (menu à lui seul juste sous Carte, en plein écran : la carte est cachée
  tant qu'il est ouvert, `Page.Full` ; d'abord Lois → Tableau politique), façon Democracy ; deux dispositions, cercle à
  secteurs (par défaut) ou colonnes, et un zoom sur l'élément choisi (`PoliticalBoardCanvas.Circle.cs`), en lecture
  seule, nation ou commune : lois par domaine, groupes et adhésion, pôles et légitimité, besoins, budget, trésor, et les
  liens loi → groupe, loi → pôle, groupe → pôle, poste du budget → pôle, groupe → chacun de ses besoins (part couverte pour ce groupe, pas de moyenne de la population) ; bâtiments par catégorie avec un menu
  déroulant qui choisit un bâtiment (groupe → bâtiment, bâtiment → besoin, bâtiment → trésor ou caisses, loi → bâtiment) ; survol qui
  éclaire, clic qui garde avec fiche et « Voir » (`GameView.PoliticalBoard`, `PoliticalBoardPage`, `PoliticalBoardCanvas`,
  `PoliticalBoardText`). Étape 3, **codée le 21 décembre 2026** : menus rangés par domaine (« rangement 2 » de l'analyse) ;
  la colonne de gauche n'a plus que Schéma de la nation, Politique, Société, Économie, Savoir, Journal et Aide ; un clic
  déplie le domaine et montre ses pages (une page par clic, sans onglets), celles de la commune choisie sous « Commune
  choisie » avec ◀ commune ▶ (`MainMenu` : `Menu`, `Page`, `HandleShortcut`) ; plus de menu Carte : « Calques ▾ » et le
  recadrage dans la barre des modes de la carte (`MapModeBar`, touche M) ; touches P, S, E, R, J, F1, Tab ; le Schéma reste
  sans raccourci. Retour à la page précédente (21 décembre 2026) : bouton « ◀ Retour » du panneau, Retour arrière ou bouton
  « précédent » de la souris, 30 pages gardées (proposition), sur la commune de la page. Mode de carte lié au domaine (21 décembre
  2026, `DomainMapMode`) : Politique → Légitimité, Société → Besoins, Économie → Propriétaire, les autres rien ; la fermeture rend le
  mode d'avant ; un mode choisi à la main l'emporte jusqu'au retour à « Monde » ; carte cachée, rien ne change. Mode de
  carte Légitimité en trois vues, **codé le 22 décembre 2026** (`LegitimacyMap`, `MapModeBar` ; Socle, « Lecture de la nation ») : « Légitimité ▾ »
  ouvre une liste à choix unique, Adhésion (par défaut), Production par mois, Pôle principal, à la place de la part de la
  commune dans la légitimité du pays ; ouvrir Politique affiche la dernière vue choisie. La lecture de la
  nation est finie. Erreurs d'affichage relevées par l'inventaire des données (étape 4 de l'analyse), **corrigées le
  22 décembre 2026** : Transport tient dans le panneau (formulaire des accords qui passe à la ligne, conditions en texte
  simple avec l'insigne du pôle), noms entiers (Schéma : groupes sur deux lignes ; Chaîne de production : largeur par
  colonne ; Stocks : « Répartition » à 240 px), légitimité au même format partout (`LegitimacyText.Amount`, une décimale,
  aussi dans la barre du haut ; plus de « −0,0 » : « < 0,1 »), Impôts → « Recettes et dépenses » tirées du relevé du trésor
  sur 30 jours (devenu « Ce que rapportent les impôts »), notifications cachées tant que le Schéma est en plein écran (depuis, les importantes s'y montrent).
  Données affichées **codées le 22 décembre 2026** (Socle, « Données affichées ») : Budget avec recettes et dépenses du mois
  et date où le trésor serait vide ; trésor et légitimité seulement dans la barre du haut et leur page ; Stocks en Total /
  Consommé par jour / Jours de réserve ; taux montrés par mois (`RateText`) ; chômage dans la barre du haut et alerte ;
  Besoins en moyenne du mois (`NeedMonthLedger`) et alerte de creux sous 80 % (proposition) ; Athanor qui dit le besoin
  sous 90 % ; noms courts des groupes. Messages et pages vides **codés le 22 décembre 2026** : bilan du mois au journal seulement par défaut (catégorie « Bilan du mois », `MessageCategory.MonthReview`), saison et année en notification ; Projets de recherche (à venir), La Promesse (sans exil) et le chantier du Grand Œuvre (avant l'acte III) grisés avec leur raison au survol (`PageAvailability`, `MainMenu.UpdateGreyed`). Forme des menus **codée le 22 décembre 2026** (étape 5 de l'analyse) : dans la colonne, légendes « Toute la nation » et « Une commune » (depuis le 28 décembre 2026 ; la liste des communes qui y était, lue comme une page « Première commune », est retirée : la commune ne se choisit que dans la pastille, test `MenuColumnTests`) ; « Légitimité de la nation » et « Légitimité de la commune » ; une icône par domaine et par page ; panneau à 900 px (proposition), page qui défile dans le panneau ; pastille du lieu à droite de l'en-tête (`PlacePill`, `IPlacePage`) à la place des listes « Commune », de la barre ◀ ▶ et des choix « Entité » ; trois niveaux de titre (`UiTheme.Section`/`ElementName`, `SheetText.Part`/`Heading`/`Rows`), plus de « brouillon » sur les boutons ; essai `--verifier-pages` (chaque page tient dans le panneau, carte cachée en plein écran seulement). Pages en plein écran **codées le 22 décembre 2026** (`Page.Full`, comme le Schéma : carte, modes et alertes cachés ; seules les notifications importantes se montrent, `NotificationStack.ImportantOnly`) : Éditeur de lois, Code civil, Groupes et attentes, Comparatif des communes, Unités de production, Construire, Chaîne de production. Couleur par rang social **codée le 22 décembre 2026** (`UiTheme.RankColor` : ouvriers turquoise, professions intermédiaires rose, cadres ivoire, aucune n'est celle d'un pôle) : Groupes et attentes (bulle au rang, pastille au pôle du troisième axe), Habitants, Évolution, Besoins. Chaîne de production et Unités de production (22 décembre 2026) : la couleur ne dit que le propriétaire ; autre commune = cadre gris en pointillés, autre préfecture = cadre gris plein, matières manquantes = triangle « ! » (`UiTheme.DrawRelationFrame`, `DrawShortageMark`). Barre du haut, partie centrale : trois propositions illustrées le 26 décembre 2026 (analyse des interfaces, étape 6), proposition 1 choisie et **codée le même jour** : un seul lieu choisi (`BarPlace` : toute la nation ou une commune, bouton de la nation, ◀ ▶, liste des lieux) commande la case d'argent (trésor de l'État ou caisse de la commune), les habitants, un indicateur au choix (`BarIndicator` : chômage, besoins, logements, adhésion, stockage) et les ressources ; chaque chiffre ouvre sa page ; alerte « Trésor vide ». Remplace le trésor et la caisse côte à côte du 8 décembre. Détail : notes techniques, section Interface.
  Choix d'un emplacement et terres altérées **codés le 28 décembre 2026** : « Choisir l'emplacement » (et le déplacement) d'un bâtiment
  d'extraction ou d'une ferme coche le filtre « Ressources minières et sols », rendu à son état d'avant à la pose ou à l'annulation, sauf si le joueur
  y touche ; ce filtre montre aussi les carrés de forêt et de terre fertile usés (orange, rouge à 60 %) ou en régénération (contour vert), état au survol
  (`LandWearLayer`, `GameView.AlteredLands`, `UiTheme.LandWearColor`) ; essai `--verifier-emplacement <dossier>`. Le filtre ne montre toujours pas les
  terres fertiles ni les forêts elles-mêmes (décidé : pas pour le moment). Bandeau de la pose (« Impossible ici : … ») placé sous la barre des modes,
  à côté du suivi, sur plusieurs lignes s'il le faut (`OverlayLayout.Banner`).
  Dessins des bâtiments **codés le 28 décembre 2026** (`BuildingBackdrop`, `UiTheme.DrawingMaterial`) : dans Unités de production, le dessin du
  bâtiment choisi en arrière-plan de la fiche, en traits clairs, calé en bas ; un fichier `game/assets/batiments/<type>.webp` par type
  de bâtiment (les 55 en ont un). Le même jour, plan de machine derrière les pages d'Économie, sauf Unités de production, place animée derrière celles
  de Société, charte calligraphiée derrière celles de Politique, et dans Savoir un dessin par page : L'Athanor et Projets de recherche (`MenuBackdrop`, `MainMenu.MenuDrawings` et `PageDrawings`, images dans `game/assets/menus/`).
- **Outils** : point du 21 décembre 2026 : `simuler` refuse une distance « commune=km » illisible, le rapport nomme un
  emplacement refusé (« hors de la carte ») ; fichiers `.bat` en ASCII et CRLF vérifiés par `SimulationToolTests`.
  Organisation revue le 28 décembre 2026 : thèmes Fonctionnalités et Affichage à la place d'Interface Godot, dans l'éditeur
  de prompt et les groupes de conversations ; dossiers `prompts/` et `notes/` à côté du dépôt.

## Où trouver quoi

| Besoin | Où |
| --- | --- |
| Règles décidées, questions « À trancher » | Document des règles (Claude Docs, voir plus haut), par recherche |
| Classes, réglages et détail d'un système | `docs/notes-techniques.md` (sections Architecture, Thème, Économie, Carte, Interface) |
| Organisation du dépôt, lancer le jeu | `README.md` |
| Travail de l'agent de la carte | `GEMINI.md`, `coordination-carte.md` (à côté du dépôt) |
| Prompts de sessions prêts | `prompts/` (à côté du dépôt) |
| Notes de passage entre chantiers, briefing et plan de la carte | `notes/` (à côté du dépôt) |
| Préparer le prompt d'une nouvelle conversation | `editeur-prompt.html` (à côté du dépôt). Il contient les identifiants des onglets du document des règles, les sections des notes techniques et les groupes de conversations : le mettre à jour quand l'un d'eux change. Il propose le numéro de la conversation et l'avance après chaque copie. |
| Maquettes | début de partie : https://claude.ai/artifact/UmQbTMaPwytPTuY7DfLtfX ; trois actes : https://claude.ai/artifact/HbnuktmxhRtVrVS84AUw97 |
