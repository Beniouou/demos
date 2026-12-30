# Projet Démos — consignes pour Claude

Jeu solo de construction de nation (Godot .NET 4.7, C#, .NET 10), en français. Le dépôt est `demos/`
(https://github.com/Beniouou/demos, branche `main`). « À côté du dépôt » veut dire : dans le dossier parent de `demos/`.

## Façon de travailler avec l'utilisateur

- Tout en **français** : réponses, commentaires, textes du jeu, messages de commit. Noms de classes et de méthodes en anglais.
- **L'utilisateur décide des règles du jeu.** Proposer, expliquer les conséquences, attendre sa validation avant
  de coder une règle nouvelle. Tout chiffre qu'on invente est marqué **« proposition »**.
- **Commit et push uniquement quand l'utilisateur écrit « Commit et push ».** Branche `main`.
- **Plusieurs agents travaillent en même temps** dans ce dossier. Ne jamais faire `git add -A` : ajouter seulement ses
  propres fichiers, et ne pas modifier ceux d'un autre chantier sans accord. Une seule session à la fois sur les fichiers
  communs de l'interface (`MainMenu`, `TopBar`, `UiTheme`, `PlayerDesk`) : regarder `git status` avant d'y toucher.
- **Une fonction se livre avec son écran** : les thèmes **Fonctionnalités** (tout ce qui n'est pas économique) et
  **Économie** font le moteur et la page dans la même conversation. Le thème **Affichage** ne sert que pour ce qui touche
  plusieurs pages à la fois (style général, barre du haut, menus, lenteur, icônes). Réutiliser l'existant (`UiTheme`,
  `SheetText`, pages voisines) ; proposer d'abord toute nouvelle couleur, tout nouveau style ou toute nouvelle forme de
  page. Fini quand le joueur peut s'en servir : tests verts, `--verifier-pages` passe, le jeu démarre sans erreur.
- Après un changement d'économie, **vérifier par la simulation**, comparer à la référence (voir « Commandes ») et montrer
  les chiffres avant de conclure. Dire honnêtement ce qui empire.

## Document des règles

La référence des règles est « Projet Démos — Règles du jeu et glossaire » (Claude Docs, projet
`47b18403-d084-4409-895c-42a8ad76b73a`). Lire **seulement l'onglet du thème**, par recherche.

| Onglet | Corps |
| --- | --- |
| Socle (boucle de jeu, modificateurs, glossaire, architecture) | `046a682f-2ba9` |
| Scénario | `263f73f3-1281` |
| Société et politique | `c9e73ed3-0ad0` |
| Économie | `4e91d5ae-f566` |
| Recherche et carte | `02e8cb45-60e1` |
| Questions à trancher et réglées | `717cb928-0cba` |
| Journal des décisions | `fa44ba42-42e2` |
| Archive : **ne jamais y écrire** | `f081bc6e-8367` |

Après chaque décision : l'écrire dans l'onglet de son thème (« (décidé le … ») et sa question dans Questions
(« À trancher » ou « Réglé »), puis ajouter une ligne en haut du tableau du Journal des décisions.

## Environnement (Windows)

- `dotnet` n'est pas dans le PATH des shells Bash : `export PATH="/c/Program Files/dotnet:$PATH"`. Ajouter
  `-nodeReuse:false` aux builds et rediriger l'entrée (`< /dev/null`), sinon la commande peut rester bloquée.
- Godot console : `C:\Users\garyv\Downloads\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe`.
  Vérifier que le jeu démarre : depuis `game/`, `--headless --path . --quit-after 300` (aucune ligne « error »).
- Pas de Python sur la machine. Pour éditer, préférer l'outil Edit ; avec `perl -0pi`, éviter `|` comme délimiteur.
- Les fichiers `.bat` restent en **ASCII** (pas d'accents) avec des fins de ligne CRLF (vérifié par `SimulationToolTests`).

## Commandes

Depuis `demos/`. `EQ` = `dotnet run --project tools/Demos.Equilibrage --` ; `CARTE` = `dotnet run --project tools/Demos.Carte --`.

| But | Commande |
| --- | --- |
| Tests | `dotnet test tests/Demos.Tests` |
| Compiler le jeu | `dotnet build game` |
| Lancer le jeu | `lancer-jeu.bat` |
| Tableur depuis le jeu | `generer-equilibrage.bat` ou `EQ generer` |
| Tableur vers le jeu | `appliquer-equilibrage.bat` ou `EQ appliquer` |
| Simulation et rapport | `simuler.bat [années] [commune[=km]] [colons]` ou `EQ simuler` (`commune` : une 2e commune, à 50 km sans chiffre ; `colons` : la capitale y envoie ses volontaires) |
| Simulation du départ d'exil | `EQ exil [années]` (console, un relevé par mois) |
| Comparaison du Service commun | `EQ service-commun [années]` |
| Éditeur de contenu | `editeur.bat` |
| Carte des chaînes, éditeur | `chaines.bat` ou `EQ chaines editer [sans-navigateur]` (http://localhost:5178/) |
| Carte des chaînes, lecture seule | `EQ chaines` (écrit `carte des chaines.html` à côté du dépôt) |
| Éditeur de carte | `carte.bat` |
| Test auto de l'éditeur de carte | `CARTE --test-sliders` |
| Mesure par taille de carte | `CARTE --mesurer-tailles [dossier]` (avec un dossier, y enregistre l'île du petit continent) |
| Images de relief d'une carte | `CARTE --relief [carte]` (déjà refaites à chaque enregistrement dans l'éditeur) |
| Petites images de la carte | `CARTE --images [--forcer]` (celles qui manquent ; toutes avec `--forcer`) |
| Galerie d'icônes | `icones.bat` ; `remplacer.bat` pour remplacer un logo |

Le tableur (`equilibrage demos.xlsx`) et le rapport (`rapport simulation.html`) sont à côté du dépôt.

**Référence actuelle** (`simuler`, 3 ans, bac à sable, usure des terres, 28 décembre 2026) : trésor **119 068** la 3e année
(98 170 la 1re, 116 799 la 2e), **5 318** habitants ; avec une deuxième commune **117 960** (5 307 habitants). La mettre à
jour ici après un changement d'économie ; l'ancienne va dans `docs/notes-techniques.md` (« Historique des références de
simulation »).

## Code et données : règles à respecter

- Dossiers : `src/Demos.Domain` (règles, **ne référence rien**), `src/Demos.Application` (`Simulation`, `World`,
  `GameView`, `PrototypeScenario`, ports), `src/Demos.Infrastructure` (`JsonContentSource`), `game/` (Godot),
  `tools/` (`Demos.Equilibrage`, `Demos.Editeur`, `Demos.Carte`, `Demos.Icones`), `tests/Demos.Tests` (xUnit).
- L'interface lit la partie par `GameView` (copies seulement) et agit par `PlayerDesk` (`game/scripts`), qui appelle
  `Simulation`. Une page par fichier (`*Page.cs`), textes dans les `*Text.cs`, styles dans `UiTheme.cs`.
- Contenu en JSON dans `game/data/` ; une carte par dossier dans `cartes/<nom>/`, la carte par défaut est nommée dans
  `cartes/carte-par-defaut.txt`. Les fichiers sont écrits par `JsonFormat` (une ligne par élément) : garder ce format.
- **Ne pas coder de réglage en dur** : un chiffre d'équilibrage va dans `BalanceSettings` et `equilibrage.json`, et
  dans la feuille Constantes du tableur (clé dans `AppliedConstants`, ligne dans `WriteConstants`, chemin JSON dans
  `BalanceApplier.Constants`). Les formules du tableur doivent suivre le jeu : la colonne « Écart » de la feuille
  Produits doit rester à 0 après `generer`.
- Les tests qui changent `Balance.Current` (réglages globaux) vont dans la collection `GlobalBalanceCollection`,
  qui tourne seule.
- Pôles (`Orientation.Code`) : EG, SE, PO, EC, **CO** (collectiviste, ancien PR), LI. Chaque brique de loi ne touche
  qu'un seul axe (vérifié par un test).
- Distances en **km** dans les règles et les réglages ; une unité de carte = 100 m (`Map/MapScale.cs`). Ne plus
  écrire « lieue ».
- Carte : toute modification de la carte ou du relief dans l'éditeur passe par `SetMap` (ou `NotifyReliefChanged`).
  Le chantier de la carte se coordonne avec l'agent Gemini dans `coordination-carte.md` (à côté du dépôt).

## État du projet (résumé au 30 décembre 2026)

**Tenir ce résumé court** : par thème, une ligne de ce qui marche et ce qui reste à faire. Pas de noms de classes, de
dates ni d'historique ici : ils vont dans `docs/notes-techniques.md`. Mécanismes du jeu et points en attente, par
thème : document « Demos — Suivi du projet » (https://claude.ai/artifact/Ah14dNu9oSc5zyj5kvreuQ).

- **Priorités**, dans l'ordre (détail : `notes/boucles-de-gameplay-a-tester.md` à côté du dépôt, et document des règles,
  Socle et Questions) : 1. débloquer la première fondation en exil (27 000 ¤ et 20 PO pour un trésor vers 50 ¤ ; règle à
  trancher) ; 2. montrer le but et ce qui manque (sortie de l'exil dans « Suivi », alertes entières et triées, carte
  centrée sur le camp) ; 3. donner un rythme à l'acte I (étapes intermédiaires, préfectures, chômage ; règles à trancher).
- **Thème et Promesse** : en jeu, du départ d'exil à la refondation. Pas codé : tension révolutionnaire par paliers,
  jauge Autorité, état d'exception (attend les crises, `prompts/prompt-crises-evenements.md` à côté du dépôt).
- **Trois actes et Grand Œuvre** : en jeu. Les simulations d'équilibrage ne les chargent pas (`Simulation.LoadActs`).
  Pas codé : conditions sociales et ombres des Œuvres, produits des étapes 2 et 3.
- **Économie** : en jeu, avec chaînes, transport, budget, aides et accords entre communes, préfectures, organismes
  (énergie, éducation), lois sur l'énergie, fondation aidée, usure des terres, Service commun. À trancher : prix
  dynamiques (`SetPrice` volontairement non branché), usage du trésor, coût du transport, règle des organismes de santé et
  des centrales électriques. Connu : une commune neuve où l'on ne bâtit rien vide sa caisse en 2 à 5 mois ; avec le Service
  commun, l'État n'a plus de réserve si le pain est acheté, et des logements manquent si le pain est public.
- **Chaînes de haut niveau** : lot 1 dans le jeu. Pas codé : créer un bâtiment du jeu depuis la carte des chaînes,
  modifier un produit.
- **Lois et politique** : en jeu. Les impôts ne se changent que par une loi. Décidé, pas codé : « Lever une corvée »
  (document des règles, Société et politique).
- **Carte** : en jeu, avec son éditeur. Pas codé : tirage de la terre d'exil dans le jeu, transport fluvial, chargements
  dessinés, autoroutes et voies ferrées.
- **Interface** : toutes les pages des domaines Politique, Société, Économie et Savoir, Schéma de la nation, Journal,
  Aide. Pas codé : recrutement des personnages, icônes de La Promesse et de la faculté, couleurs du propriétaire sur la
  carte et dans les listes. Écarté pour l'instant : mode de carte « trafic », forêts et terres fertiles dans le filtre des sols.
- **Outils** : en service (voir « Commandes »).

## Où trouver quoi

| Besoin | Où |
| --- | --- |
| Règles décidées, questions « À trancher » | Document des règles (voir plus haut) |
| Classes, réglages et détail d'un système | `docs/notes-techniques.md`, **par section** (Architecture, Thème, Économie, Carte, Interface), jamais en entier |
| Présentation du dépôt, lancer le jeu, version Linux | `README.md` |
| Travail de l'agent de la carte | `GEMINI.md` (dans le dépôt), `coordination-carte.md` (à côté) |
| Prompts de sessions, notes entre chantiers | `prompts/` et `notes/` (à côté du dépôt) |
| Préparer le prompt d'une nouvelle conversation | `editeur-prompt.html` (à côté du dépôt) : le mettre à jour quand changent les onglets du document des règles, les sections des notes techniques ou les groupes de conversations |
| Maquettes | début de partie : https://claude.ai/artifact/UmQbTMaPwytPTuY7DfLtfX ; trois actes : https://claude.ai/artifact/HbnuktmxhRtVrVS84AUw97 |
