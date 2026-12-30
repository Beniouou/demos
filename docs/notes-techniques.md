# Projet Démos — notes techniques

Détail de l'implémentation, sorti du CLAUDE.md le 5 décembre 2026 pour l'alléger. Ce fichier est une référence :
le lire par section (recherche d'un nom de classe ou d'un thème), jamais en entier. Le mettre à jour quand on change
le code d'un thème ; le CLAUDE.md ne garde que les consignes et un résumé.

## Historique des références de simulation

Le tableur (`equilibrage demos.xlsx`) et le rapport (`rapport simulation.html`) sont **à côté** du dossier `demos/`,
hors du dépôt. Référence : trésor **119 068** la 3e année (98 170 la 1re, 116 799 la 2e, 5 318 habitants ; avec une deuxième commune **117 960**, 5 307 habitants), depuis l'usure des terres du 28 décembre 2026. Avant : 119 067 la 3e année (98 173 la 1re, 116 820 la 2e, 5 319 habitants ; avec une deuxième commune **117 802**, 5 310 habitants), depuis le combustible payé par les bâtiments publics du 27 décembre 2026. Avant : 118 906 (avec une deuxième commune 117 940), depuis le personnel des écoles et la réserve de points du 27 décembre 2026. Avant : 118 891 la 3e année (98 130 la 1re, 116 698 la 2e, **5 319** habitants ; avec une deuxième commune **117 862**, 5 308 habitants), depuis les routes du 5 décembre 2026 (sentiers gratuits ouverts par le trafic, routes construites par le joueur : plus de coût en argent pour les liaisons nées du trafic). Avant : 118 169 (97 680 la 1re, 116 052 la 2e ; avec une deuxième commune 109 637, 5 303 habitants), depuis l'équilibrage du 29-30 novembre 2026 : emplois du départ (carrière 60, camp de bûcheron 150, ferme 600, mine de charbon d'État 250, boulangerie 230, scierie 80, meubles 60, distillerie d'État), loyer d'État 0,1 versé à la commune, allocation chômage communale 0,2 au départ, dotation 55 par habitant. Avant : 123 263 (5 081 habitants ; 74 125 avec une deuxième commune) depuis le stock propre des bâtiments et le grenier à 180 000 (28 novembre 2026). Relevé du 28 novembre 2026 avant ce changement : trésor 984 la 3e année (88 904 la 1re, 48 576 la 2e ; identique avant
et après le début de partie scénarisé, la baisse vient d'avant, sans doute du budget de l'État). Ancienne référence : trésor 254 865 la 3e année (`simuler`, 3 ans, départ préréglé, depuis la crise, l'école et le seuil de pollution à 0,3 du 23 novembre 2026 ; 255 091 depuis les moteurs de l'axe Propriété ; 252 286 depuis les
objets durables et la chaîne du fer réduite du 20 novembre 2026 ; 252 563 avec la chaîne à 10, 3 et 3 emplois ; 255 632 avec les seuls biens durables ; 251 118 depuis l'ordre
de la journée par étapes de la chaîne ; avant : 251 177 depuis les routes des bâtiments, 252 207 depuis
l'atelier de matériaux d'État, 258 846 avant lui ; le chiffre sans loi, 410 815, date d'avant l'atelier). Avec une deuxième
commune (`simuler 3 commune`) : **118 701** depuis la crise et le seuil de pollution (114 571 depuis les moteurs de l'axe Propriété, 114 738 depuis les objets durables, 114 268 depuis la durée des trajets du 20 novembre 2026, 114 271 depuis les échanges de
matières, 114 954 avant eux,
114 989 avant l'ordre par étapes, 116 018 avant les routes des bâtiments, 141 622 avant les routes).

## Architecture et données

- `src/Demos.Domain` : règles, sans dépendance (`Economy/`, `Politics/`, `Population/`, `Map/` avec `MapVectorData.cs`).
  `src/Demos.Application` : `Simulation` (journée, mois, saison, année), `World`, `PrototypeScenario`, ports.
  `src/Demos.Infrastructure` : `JsonContentSource`. `game/` : Godot.
  `tools/Demos.Equilibrage` : tableur, appliquer, simuler, création de contenu (`ContentCreator`), carte des chaînes
  (`ChainMap`, 30 novembre 2026 : modèle `Chaines/carte-chaines.html` où sont collés `products.json`, `buildings.json`
  et le plan `Chaines/plan-chaines.json` — le canevas des chaînes transcrit : produits par niveau à partir de 0 (comme les listes de bâtiments, renumérotés le 1er décembre 2026 ; le canevas disait tier 1 à 4), genre,
  recettes avec bâtiment et flèches « incertain », listes de bâtiments par niveau ; la page dessine jeu et plan,
  le prévu en pointillé, et liste les écarts : produit utilisé que rien ne produit, à créer, recettes à coder… ; vue
  « Bâtiments et construction » : bâtiments en bandes par liste du plan, chacune avec son `materiau`, et en colonnes par
  type (catégorie du jeu, `categorie` du plan pour un bâtiment absent du jeu), flèches des matières de
  construction du jeu, écarts de matière, de niveau, sans construction, sans recette, prévus ou hors des listes).
  Éditeur (1er décembre 2026, `ChainServer` : `HttpListener` sur localhost) : bouton « Éditer » ; la page modifie le plan
  (produits, recettes, bâtiment, matières par Ctrl+clic sur la carte dans la recette « active », listes de bâtiments,
  matière de chaque liste), le renvoie en entier (`POST /plan`, écrit tel que la page le met en forme), « Annuler »
  (Ctrl+Z). `valide` : décidé par l'utilisateur (flèche verte) ; `incertain` : à vérifier. Un produit ou une recette
  validés passent au jeu (`POST /jeu`, `ChainServer.AddToGame`) comme dans l'éditeur de contenu : tableur appliqué,
  `ContentCreator.AddProduct` (avec `ProductDraft.Family`) ou `AddRecipe`, `Save` (le jeu doit démarrer), tableur refait.
  Bâtiment du jeu (même jour) : fiche d'un bâtiment en édition, « Modifier dans le jeu… » (nom, type, niveau, liste,
  emplois, description, construction, recettes remplacées ensemble : `ContentCreator.UpdateBuilding`, `BuildingEditDraft`,
  `ConstructionDraft` ; un bâtiment sans emplois qui en reçoit prend les salaires de l'atelier, proposition) et
  « Supprimer du jeu… » (`RemoveBuilding`, refusé si `UsesOf` le trouve ailleurs : autres fichiers de game/data, cartes,
  code de `src` et `game/scripts`). Toute demande au jeu est d'abord essayée à blanc : un refus ne touche à rien.
  Lot (même jour) : `-- chaines lot fichier.json [sans-tableur]` passe au jeu une suite de demandes en une fois
  (`ChainServer.AddLotToGame` : essai à blanc, tableur appliqué, lot, `Save`, tableur refait ; « sans-tableur » saute le
  tableur). Sortes : `produit`, `recette`, `batiment-creer`, `batiment-modifier` (partiel : le reste tel quel,
  `ContentCreator.CurrentBuilding` ; `remplacerRecettes` change une recette par ses anciennes matières),
  `batiment-supprimer`. Lot 1 des chaînes de haut niveau : `Chaines/lot-1.json` (21 produits dont lingot d'or et baies,
  recettes de forge, d'atelier, du haut-fourneau et de l'usine — 100 emplois chacun —, Zone de cueillette, charrette en
  planche + bois, constructions du château d'eau, de la gare, du silo, du théâtre et de l'Athanor ; quantités en
  propositions). Passé sans le tableur, qui n'avait pas les dernières constantes ; simulation inchangée (118 169). La
  préfecture se bâtit en matériaux de prestige (décidé le même jour ; les tests de préfecture les donnent par
  `PrefectureTests.GivePrefectureMaterials`).
  Faculté (même jour, `faculte`, `Simulation.FacultyTypeId`) : une université moins efficace, liste 1 du plan, 25 emplois,
  50 places d'enseignement avancé, 0,5 point par élève, 140 matériaux de niveau 1 en 60 jours (propositions) ; pas
  d'icône propre (`game/scripts` non touché). Repère des niveaux (décidé le même jour, sans effet dans le jeu) : acte I
  = niveaux 0 à 2 (et 2*), acte II = 3 et 4, acte III = 4 et plus.
  Pastilles B et E (même jour) : bâtiment posé au départ du bac à sable (`partie-depart.json`) ou de l'exil
  (`partie-exil.json`), données `departs` de la page ; bandeau dans sa fiche, pas de bouton « Supprimer du jeu ».
  Grille commune (même jour) : la vue choisie à gauche, l'autre à droite en grisé (case « l'autre vue en grisé »),
  sur les mêmes bandes (`coteProduits` / `coteBatiments` → bandes « mat », niveaux 0, 1…, « bas » ; une liste 2* va dans la
  bande 2) ; au clic, liens en tirets bleus vers l'autre côté (`croises`).
  Niveaux (même jour) : bouton « + Niveau » (vue Produits : `niveauxProduits` du plan, une bande vide par niveau sans
  produit ; vue Bâtiments : une liste de plus) ; un niveau ou une liste vides se retirent depuis le panneau des écarts.)
  Pas encore : créer un bâtiment dans le jeu depuis la carte, modifier un produit du jeu.
  `tools/Demos.Editeur` : fenêtre de l'éditeur de contenu.
  `tools/Demos.Carte` : éditeur cartographique vectoriel (classes partielles `MapEditorForm`, `Tools`, `IO`, `Testing`).
  `tests/Demos.Tests` : xUnit.
- Contenu dans `game/data/` : `products.json`, `buildings.json`, `besoins.json`, `equilibrage.json` (réglages de
  l'économie, `BalanceSettings`, lus via `Balance.Current`), `partie-depart.json` (partie de départ et lois du départ
  préréglé), `lois.json` (catalogue des lois : domaines, briques, modèles ; voir `Politics/LawBook.cs`),
  `cartes/<nom>/` (une carte par dossier : `carte.json`, définition vectorielle du monde, `VectorMapDefinition`, et ses images de relief ; la carte par défaut est nommée dans `cartes/carte-par-defaut.txt`, aujourd'hui `origine` ; `essai-1` est une carte d'essai ; chemins dans `Demos.Infrastructure/MapFiles.cs`, `JsonContentSource(…, mapName)` lit une carte par son nom, la carte par défaut sinon, l'ancien `carte.json` à la racine en secours ; Godot : `MapData.LoadVectorMap(mapName)`, `MapRelief.Load(dossier)`), `promesses.json` (les 26 Promesses des exilés,
  une par combinaison de 1 à 3 pôles, et leurs noms : `Politics/PromiseDefinition.cs`, `LoadPromises`, feuille Promesses du
  tableur où le nom se change ; sans effet sur la partie pour l'instant). `engagements.json` : les 42 engagements de La Promesse
  (`Politics/EngagementDefinition.cs`, de principe ou concrets, par pôle ; `LoadEngagements`, feuille Engagements du tableur ;
  chaque engagement a ses `rules` : l'acte qui le rompt ; `towardOpposite` avec une `brick` et une `direction` : cette
  brique, dans ce sens, vers le pôle opposé seulement, pour les briques dont les pôles dépendent du sujet comme
  l'impôt des entreprises, 28 novembre 2026). La Promesse dans la partie : `World.PromiseState` (`PromiseState` :
  engagements, blessures, mois sous le seuil, `Torn`), `Simulation.Promise.cs` (`ChoosePromise`, `PromiseGauge`, trahisons
  notées à l'entrée en vigueur des lois et sur les actes, méfiance `SocialClass.Distrust`, `RunPromiseMonthly`, `Refound`),
  lecture `GameView.Promise()` ; réglages `Promise…` (feuille Passages). Début de partie et interface : voir « Thème,
  Promesse et fin de partie » et « Interface Godot ».
- Codes des pôles (`Orientation.Code`) : EG, SE, PO, EC, **CO** (collectiviste, ancien PR « protectionniste », renommé
  le 23 novembre 2026 partout : code, `lois.json`, `promesses.json`, icône `pole-co-collectiviste.svg`), LI. Axes
  indépendants : la redistribution relève de la Hiérarchie, la Propriété de qui possède et gère ; chaque brique de
  `lois.json` ne touche qu'un axe (test `Chaque_brique_de_loi_ne_touche_qu_un_seul_axe`). Les moteurs de l'axe Propriété
  dans `ClassTransitions` (23 novembre 2026) : expérience du travail (`isStruggling` = `World.Wages.IsStruggling`, lieu
  public ou SCOP qui va bien → CO, en difficulté → LI, l'inverse pour le privé) et propriété (`OwnerClassId`) ; le manque
  d'argent et le chômage (la crise) poussent vers EG ou SE selon la confiance (adhésion) et le déclassement ; les
  prélèvements lourds vers SE ; l'école enseigne La Promesse (`World.Promise`, `SocialClass.SeasonPupils`). Tous les réglages
  des passages sont dans `BalanceSettings.Transition…` (feuille Passages du tableur, `Book.TransitionRows`, `ApplyTransitions`) ;
  `pollutedThreshold` 0,3 (écologie en retrait). Pas codés : licenciés, expropriation.
- **Ne pas coder de réglage en dur** : un chiffre d'équilibrage va dans `BalanceSettings` et `equilibrage.json`, et
  dans la feuille Constantes du tableur (clé dans `AppliedConstants`, ligne dans `WriteConstants`, chemin JSON dans
  `BalanceApplier.Constants`). Les formules du tableur doivent suivre le jeu : la colonne « Écart » de la feuille
  Produits doit rester à 0 après `generer`.
- Les fichiers JSON sont écrits par `JsonFormat` (une ligne par élément) : garder ce format si on les modifie à la main.
- Les tests qui changent `Balance.Current` (réglages globaux) vont dans la collection `GlobalBalanceCollection`,
  qui tourne seule.

## Thème, Promesse et fin de partie : état actuel (résumé)

Décidé du 21 au 25 novembre 2026, détaillé dans le document des règles (section « Thème : l'exil et la promesse », et
« Fin de partie ») ; lire seulement le passage utile.
- Thème : l'exil, la promesse et la dérive (idées des *Dépossédés*, sans ses noms). Intention : responsabilité envers le
  peuple, pas de dilemmes perdant-perdant. Principes : le jeu pose les problèmes sans proposer de solution ; tout se
  répare, sauf la révolution.
- Deux modes : avec La Promesse (principal) et bac à sable. La Promesse vise 1 à 3 axes (26 combinaisons nommées,
  `promesses.json`) et un engagement par axe (de principe ou concret, 42 au catalogue, `engagements.json`). Un engagement
  porte sur un acte, jamais bloqué ; le rompre est une trahison.
- Deux jauges, deux fins : la tension révolutionnaire (le pouvoir, par paliers, toutes les classes ; décidée, **pas codée** :
  la révolution reste l'ancienne règle) et la jauge de la promesse (le peuple ; **codée** dans la simulation, voir
  Architecture). Pacte déchiré → terminer, bac à sable ou refonder (crise + cicatrice). Le texte signé s'efface avec la
  jauge (codé le 27 novembre 2026, `SignedText`). Une jauge **Autorité** de l'État (dérive autoritaire, pas un 4e axe) est décidée, pas codée.
- Début de partie (décidé et **codé** les 27 et 28 novembre 2026, maquettes : canevas « Démos — début de partie et
  Promesse », https://claude.ai/artifact/UmQbTMaPwytPTuY7DfLtfX) : on nomme son peuple, on choisit La Promesse et un
  engagement par axe, 3 lois de l'An I (acte fondateur, gratuites ; une loi qui favorise un pôle opposé à La Promesse
  ou qui romprait un engagement est refusée et grisée, `PrototypeScenario.FoundingLawProblem`, 28 novembre 2026 ;
  essai : `--assistant lois`), on recopie la première et la dernière phrase du serment et on signe à la
  souris. Serment : `PromiseOath` (première phrase par Promesse, champ `opening` de `promesses.json`, colonne G de la
  feuille Promesses ; phrases de pôle dans `PromiseOath.PhraseOf` ; dernière phrase, décidée le 28 novembre 2026 :
  « Que ceci soit notre Promesse : que cette terre en soit témoin, et que nos enfants seuls nous jugent. »). Départ d'exil : `game/data/partie-exil.json`
  (1 000 exilés 900/90/10, au pôle de La Promesse sur ses axes, pôle du bac à sable ailleurs ; camp de base, puits, ferme
  300, moulin 40, boulangerie 40, bûcheron 100, grenier, abris 700 places ; trésor 5 000, richesse au cinquième, 5 jours de
  farine, 10 charrettes, outils et objets durables à moitié, chauffage au bois), `ScenarioDefinition.Provisions` /
  `Carts` / `ToolShare` / `PossessionShare`, `ExileStart`, `PrototypeScenario.Create(content, laws, exile)` (terre d'exil
  tirée au hasard parmi `AllExileSites`, la commune de base si la carte n'en a pas). Bâtiments d'extraction du départ
  posés à `ExtractionMinDistance` (3 km, décidé le 8 décembre 2026) au moins des communes et des autres bâtiments
  (`ExtractionSites.NearestSite` avec distance minimale, cercles tous les 500 m), pour qu'on les voie sur la carte ; la
  même distance est exigée à la construction et au déplacement (`ExtractionSites.CrowdingProblem`, `World.MapNeighbours`,
  appelé par `World.ExtractionSiteProblem`, qui prend `exceptBuildingId` pour un bâtiment qu'on déplace). Contrôle avant un acte :
  `Simulation.PromiseBreachesOf…` (brouillon, vente, nationalisation, fondation, construction), lu par
  `GameView.PromiseBreachesOf…` (`PromiseBreachView`). `PromiseState.PeopleName`, `FoundingLaws`, `Signature`, `Oath`.
  Simulation du départ : `dotnet run --project tools/Demos.Equilibrage -- exil [années]` (un relevé par mois, sans rien
  faire : 993 habitants au bout d'un an, la faim faute de pain monte de 13 % à 40 % car la boulangerie perd des ouvriers,
  la jauge glisse de 1 à 0,82). Terre d'exil = zone ingrate de la carte (prompt `prompts/prompt-terre-exil-carte.md`).
- Victoire : le Grand Œuvre, né d'une recherche philosophique au fil de trois actes (noir, blanc, rouge), choisi par le
  joueur (coût d'adhésion), achevé pacte intact ; épilogue selon la société (décidé le 30 novembre 2026, **codé** le même
  jour ; maquettes : canevas « Maquettes des trois actes », https://claude.ai/artifact/HbnuktmxhRtVrVS84AUw97). Contenu :
  `game/data/grand-oeuvre.json` (12 Œuvres exclus par des pôles, trace de l'histoire et sa référence, 3 étapes dont seule
  la première a des produits — les autres attendent les chaînes de haut niveau ; 4 questions, 3 réponses, 2 épreuves
  chacune ; textes d'épilogue en brouillon), `Domain/Acts/` (`GreatWorkCatalogue`, `ActsState`), `LoadGreatWorks`.
  Moteur : `Simulation.Acts.cs`, qui ne tourne qu'après `Simulation.LoadActs(catalogue)` (le jeu l'appelle ; les
  simulations d'équilibrage ne la chargent pas, leurs chiffres ne changent pas) : sortie de l'exil (`ExileConditions`,
  besoins Food/Housing/Leisure ≥ 90 % 12 mois, 2 préfectures, 3 communes, 2 facultés ou universités — une université compte comme une faculté —, pacte intact), Athanor
  (bâtiment `athanor`, unique, `AthanorProblem` dans `Build`), pensée (`ThoughtRate` : Athanor 4 + 2 par université + 1 par faculté, `FacultyThought`, constante `PenseeFaculte`,
  × besoins × adhésion, plafond total ÷ 540 jours ; total 7 200), questions à chaque quart, `AnswerQuestion`,
  `ChooseTrial`, épreuves (`TrialKind`, `Holds`, mois de suite comptés au bilan du mois), trois voix (`ProposeWorks` :
  histoire = trace ÷ référence, pensée = réponses, peuple = le moins rejeté), `ChooseGreatWork` (méfiance des classes
  qui le rejettent), chantier (`RunGreatWorkDaily` : stock de l'État de chaque commune, au plus 1/n de chaque produit
  par commune), `RenounceGreatWork` (ruine, méfiance, blessure `PromiseState.Wound`), refondation (l'Œuvre exclu devient
  ruine sans prix), `Epilogue()`. Réglages `Exile…`, `AthanorThought`, `UniversityThought`, `ResearchThought`,
  `ResearchMinDays`, `GreatWork…`, `Epilogue…` (feuille Constantes : `Exil…`, `Pensee…`, `Recherche…`, `Oeuvre…`,
  `Epilogue…`). Lecture `GameView.Acts()` (`GameView.Acts.cs`), actions `PlayerDesk.Acts.cs`. Interface : Recherche →
  « L'Athanor » (`AthanorPage`), menu « Grand Œuvre » → « Le chantier » (`GreatWorkPage`), écrans `ActScreens.cs`
  (`ResearchAnnouncement`, `GreatWorkChoiceScreen`, `EpilogueScreen`), branchés dans `Main.Acts.cs`. Essais :
  `--acte annonce|athanor|choix|chantier|epilogue`. Tests : `GreatWorkTests`. Pas codé : les conditions sociales et les
  effets des ombres de chaque Œuvre, l'Autorité dans l'épilogue, la carte qui permet ou non un Œuvre, les compteurs
  exacts (forêts abattues, communes au bord de l'eau : remplacés par les fermes et camps bâtis, et les ports).
- Codé à côté : école qui enseigne La Promesse, crise solidarité/repli, axes indépendants (CO collectiviste), moteurs de
  l'axe Propriété, expansion par la loi (briques Extension, Défrichement), vote à crédit, usure de la légitimité, coûts
  fixes indexés. L'état d'exception attend la définition des crises (prompt `prompts/prompt-crises-evenements.md`).
- Prompts prêts, à côté du dépôt : `prompts/prompt-debut-de-partie.md` (UI et scénario du début de partie),
  `prompts/prompt-trois-actes.md` (les trois actes et le Grand Œuvre), `prompts/prompt-crises-evenements.md`, `prompts/prompt-terre-exil-carte.md`.

## Économie : état actuel (résumé)

Nouvelles communes (20 novembre 2026) : `Simulation.Build(structure, mode, position, size)` → `ConstructionOutcome` ; matériaux
selon `Simulation.PlanConstruction` (`ConstructionPlan` : réserve, stock de l'État, achat ici, puis la commune la plus proche qui
échange, avec perte, trajet ajouté au chantier, une journée de capacité au plus ; texte `GameView.DescribePlan`) ; taille 10 % à
100 % (`BuildingType.Sized`, `ConstructionQuantity`, réglages `buildingMinUnits/Materials`) ; zones limitées (`Map/ZoneCapacity`,
`World.ZoneUsage` / `ZoneProblem`, rayon `zoneRadius`, densités `zoneDensityFertile/Forest/Deposit`) ; les outils comptent dans
`Trade.BuildingDemand`. Interface : `ConstructionPage` (taille − +, origine des matériaux, zone vérifiée à la pose).
Déplacer un bâtiment d'extraction (décidé et codé le 29 novembre 2026, `Simulation.Move.cs`) : bâtiment public posé sur
la carte, dans sa commune ; `MoveProblem`, `MoveSiteProblem` (règles de la construction, sa propre place exclue :
`World.ZoneProblem(…, exceptBuildingId)`), `PlanMove` (`moveMaterialShare` 25 % des matériaux de sa construction à sa taille,
via `PlanMaterials` comme un chantier), `MoveBuilding` (paie, nouvelle position tout de suite, `World.StartMove`) ; arrêt de
`moveDays` (10) + trajet des matériaux : `World.Moves`, production nulle par `WorkEffectOf` dans `WorkDay`, salaires payés ;
fin : `AdvanceMoves`, événement `BuildingMoved`. Lecture `GameView.MoveOf` (`BuildingMoveView`), action `PlayerDesk.Move` ;
Unités de production : section « Déplacer » et pose sur la carte. Constantes `DeplacementMateriaux`, `DeplacementJours`.
Chantiers du début de partie (28 novembre 2026) : `ConstructionCost` a une matière principale (`ProductId` nullable,
`Quantity`) et `OtherMaterials` (JSON `otherMaterials`) ; `Materials` les liste, vide pour un chantier sans matière
(`CanBeBuilt` : une durée suffit) ; `BuildingType.ConstructionMaterials(size)` ; `Simulation.PlanConstruction` rend un
`ConstructionPlan` d'une `MaterialPlan` par matière. Camp de bûcheron : rien ; carrière : 600 bois ; atelier : 200 bois +
100 pierre. Logement de fortune (`logement-fortune` : 100 bois, 15 jours, 200 places, sans loyer) :
`BuildingType.HousingQuality` / `Structure.HousingQuality` (0,5), `SocialClass.HousingSatisfaction` (par `Housing`, les
meilleurs logements remplis d'abord), lue par `Consumption` ; les abris du départ d'exil en sont. Tableur, feuille
Bâtiments : colonnes « Deuxième matériau de construction », « Quantité du deuxième matériau », « Qualité des logements ».
Stocks (28 novembre 2026) : chaque bâtiment qui produit a un stock propre de `ownStockDays` (15) jours de sa production à
plein régime (`Storage.OwnStockOf`, sorte `StorageKind.Own`, rangé en premier, durée de vie de base, pas pour un produit
qui ne se stocke pas ni pour un bâtiment qui a déjà un stockage), compté dans `Storage.CapacityOf` / `World.StorageCapacity` ;
grenier à 180 000 (six mois de vivres pour 1 000 habitants). Constante du tableur `JoursStockBatiment`.
Familles de produits (21 novembre 2026, sans effet sur la partie) : `ProductDefinition.Family` (`ProductFamily`, champ
`family` de `products.json`, test `Chaque_produit_a_une_famille`) ; noms et rangement dans `game/scripts/ProductFamilies.cs` ;
Économie → Stocks (`StocksPage` : famille → produit avec son total → répartition par commune ; stockage des communes en
bas) et Communes → Statistiques (`ProductionStatsPage`) rangés par famille, repliables.
Objets durables (20 novembre 2026) : `ProductDefinition.UsageDays` (vêtements, meubles, poterie, outils, charrette) ;
habitants : `SocialClass.Possessions`, possession visée `possessionByRank`, rachat de l'usure + `possessionCatchUp` du manque
(`Consumption`, seulement si le produit a une durée d'usage), équipés au départ (`Consumption.EquipFully`) ; bâtiments :
`Tools` (stock `World.ToolStockOf`, `toolsPerJob`, pénalité `toolShortagePenalty` via `World.ToolEffectOf` dans `WorkDay`,
stock offert au départ et en fin de chantier) ; chaîne du fer d'État au départ (mine de fer 3 emplois, forge 1, atelier d'outils 1) ;
charrettes : `Carts`, `World.CartStockOf` / `SetWantedCarts` (`Simulation.SetWantedCarts`, `PlayerDesk.SetWantedCarts`),
`cartCapacity` ajouté à `World.ShippingCapacity`. Tableur : colonne « Durée d'usage (jours) » de Produits
(`Layout.ProductUsage`), constantes `Possession…`, `Outils…`, `CapaciteCharrette`.
Ordre de la journée (20 novembre 2026, `WorkDay.Run`) : les bâtiments travaillent par étapes de la chaîne
(`WorkDay.ChainStages`), la production d'une étape sert la suivante le jour même ; dans une étape, une matière qui manque
est partagée au prorata du besoin (`ShortageRatios`, plafond `marketCap` de `Supply.Acquire`), puis ce qui reste est
offert aux autres. Échanges entre communes (`Trade.RunDaily`, le soir après les habitants) : tous les produits qui se
stockent, au-delà de la demande de demain (habitants + `Trade.BuildingDemand`) moins la production du jour ; seulement si
l'une des deux communes a un bâtiment de catégorie Logistique (`Trade.CanTrade`, `World.HasLogisticsBuilding`, aussi pour
les lignes) ; les chargements (`Shipment`, `World.ShipmentsInTransit`, aussi ceux des lignes entre communes, vers la réserve
du client) prennent `Roads.TravelDays` jours (distance ÷ vitesse de la liaison : réglages `transportSpeedTrail/Path/Road`,
`Simulation.TravelDaysBetween`) et avancent chaque matin (`Trade.Advance`, péremption de chaque nuit comptée en perdu en
route) ; une commune commande sa demande nette × la durée du trajet, moins son stock et ce qui est déjà en route.
Capacité d'envoi (`World.ShippingCapacity` : réglages `shippingCapacityLevel1/2` selon le niveau des bâtiments logistiques ;
`Trade.CapacityHolder` : celle de la commune qui envoie, sinon de celle qui reçoit), prise d'abord par les lignes entre
communes puis partagée au prorata entre les échanges du soir ; utilisée le dernier jour : `World.ShippingCapacityUsed`.
Interface (20 novembre 2026) : Communes → Transport (`TransportPage`) — colonne « Durée » des liaisons, sections « Capacité
d'envoi » et « Chargements en route » (`GameView.TravelDays`, `ShippingCapacityOf`, `ShipmentsFrom` / `ShipmentsTo`) ;
Statistiques — colonne « En route » (`ProductFlowView.InTransit`, relevé comme le stock). Le tableau des Statistiques (corrigé le 22 décembre 2026) : flux du dernier mois fini, mais stock, en-route et prix du jour (`ProductFigures.ForTable`), pour concorder avec le volet « Ressources » et Économie → Stocks. Prix de départ = coût de revient du bâtiment de référence + 30 % ; entreprises privées et SCOP avec caisse propre
(réserve de 30 jours, le reste aux propriétaires) ; licenciements et embauches au changement de mois (public 2 %,
SCOP 5 % après une baisse de salaire jusqu'à −20 %, privé 15 %), faillite sans argent ; énergie (chauffage, eau) payée
par chaque bâtiment ; impôt sur la richesse des habitants (État 0,3 %, commune 0,2 % par jour). Écrits mais
désactivés : TVA sur la valeur ajoutée, épargne progressive des entreprises. Questions ouvertes principales :
à quoi sert le trésor (l'État ne redépense pas ce qu'il encaisse), prix dynamiques.
Stocks communaux (décidés et codés le 8 décembre 2026) : un bâtiment public est **communal** par défaut ;
`Structure.StateOwned` le donne à l'État. `PublicOwnership.IsStateRun` (à l'État, sans commune, ou géré par une
préfecture) et `PublicOwnership.SellerOf` choisissent le vendeur : `Market.StateSellerId` (`etat:{commune}`, ventes au
trésor) ou `Market.CommuneSellerId` (`commune:{commune}`, ventes à la caisse de la commune, `Simulation.PaySellers`).
Le propriétaire paie les salaires (`WorkDay`) et les achats (`Supply.PayerOf(…, stateRun)`) ; `SupplyLines` facture
une ligne entre deux propriétaires différents, même dans une commune. Lecture : `World.CommuneHoldingsOf`,
`CommuneQuantityOf`. Chantiers : `PlanConstruction(…, stateOwned)` et un `Builder` (commune : caisse et stock de la
commune ; État : enveloppe Chantiers, stock de l'État, puis achat au stock de la commune, `BuyForWorks`) ; routes
(`RoadBuilderOf`) et déplacements (`MoveBuilderOf`) suivent leur payeur. Les actes (épreuves, Grand Œuvre) prennent
par `TakeForState` : stock de l'État, puis achat au stock de la commune (enveloppe Chantiers). Changer de propriétaire :
`Simulation.TrySetStateOwned` (`Simulation.Ownership.cs`, `OwnerChangeOutcome`) ; vers l'État, coût en légitimité CO
du rachat d'une nationalisation prospère (`OwnerChangeLegitimacyCostOf`, dépense `OwnerChange`) ; retour gratuit. La
nationalisation laisse le bâtiment communal. Simulation inchangée (les bâtiments publics étaient déjà payés par la caisse
de la commune) ; les provisions du départ d'exil, au stock de l'État, se vendent désormais au profit du trésor.
Aide aux communes pauvres (décidée et codée le 8 décembre 2026). Dotation de projet : `Simulation.Build(…, projectGrantShare)`
et `PlanConstruction(…, projectGrantShare)` ; prise seulement si `NeedsProjectGrant` (chantier communal, matériaux trouvés,
caisse seule insuffisante), bornée par `ProjectGrantMaxShare` (réglage `DotationProjetPlafond`, 0,8) ; la caisse de la
commune et le poste Chantiers paient ensemble par `SharedFund` (dans `Builder`). Rallonge : poste `BudgetItem.Supplements`
(`BudgetRallonges`, 20 000, pôle CO), `Simulation.SetCommuneSupplement`, état dans `World.CommuneAid`
(`Domain/Economy/CommuneAid.cs`) ; versée par `PayGrantsIfDue` sur le poste Rallonges, le manque pris sur la masse des
dotations. Prêt : loi « Prêts aux communes » (domaine Monnaie, briques `pret-communes`, `-taux`, `-duree`, pôles LI/CO,
modèle `prets-communes`), lue par `LawBook.CommuneLoanTermsOf` ; `Simulation.TryLendToCommune` (`Simulation.Aid.cs`,
`CommuneLoanOutcome`), pris sur le poste Investissements, un prêt à la fois ; mensualité constante
(`CommuneAid.MonthlyPaymentOf`) retenue sur la dotation (pas la rallonge) et rendue au poste Investissements. Interface :
Construire (« Dotation de projet », visible quand elle sert), Économie → Budget (colonnes Rallonge et Prêt, section
« Aider une commune »). Simulation inchangée (aucune aide sans le joueur).
Accords entre communes (décidés et codés le 8 décembre 2026) : `CommuneAccord` et `AccordPrice` (Marché LI, Coûtant CO =
prix ÷ (1 + marge), Don EG) dans `Domain/Economy/CommuneAccords.cs` ; `CommuneAccords.RunDaily` appelé dans
`RunDailyCalculations` juste après les lignes entre communes (avant `Trade.RunDaily`) : prend au vendeur `commune:{A}`
(`Market.TryDeliver`, recette versée par `PaySellers`), dans la capacité qui reste, ce que la caisse de B peut payer ;
perte en route, trafic, `Shipment` avec le vendeur `commune:{B}` (arrive dans son stock). `World.CommuneAccords`,
`World.AccordDeliveries`. Signature `Simulation.TrySignAccord` (`Simulation.Accords.cs`, `AccordOutcome`) : coût
`CommuneAccords.LegitimacyCostOf` (réglages du vote du budget, valeur d'un an au prix du marché), à crédit, dépense
`CommuneAccord` ; `BreakAccord` gratuit. Lecture `GameView.AccordsOf`, `AccordCostOf`, `AccordProducts` ; actions
`PlayerDesk.Accords.cs` ; interface `TransportPage.Accords.cs` (Communes → Transport).
Des préfectures qui comptent (décidé et codé le 27 décembre 2026) : `Extension.Compute(…, staffingOf)` ; une préfecture fait
compter au niveau au-dessus `EntityLoad.ReportedPopulation` = sa population comptée + (1 − postes pourvus) × le reste de ce
que comptent ses entités ; sa propre charge ne change pas. `World.PrefectureSeatOf` (siège bâti ou null),
`PrefectureStaffingOf` (postes productifs pourvus la veille ÷ capacité, 0 en chantier), `PrefectureResidents`,
`PrefectureFundOf` / `PrefectureFundBalanceOf`. Poste `BudgetItem.Prefectures` (par habitant, réglage
`budgetPrefecturePerResident` = 2, constante `BudgetPrefectureParHabitant`, pôle CO), versé par `PayPrefectureGrantsIfDue`
(`Simulation.Prefectures.cs`) après les dotations, une fois par mois et par préfecture au siège bâti
(`World.PrefectureGrantsPaidFor`). Routes : `World.FundOf` rend la caisse de la préfecture (`PaysFromPrefectureFund`), sinon
le poste Routes ; `World.RefreshRoadPayers` après une fondation ou un rattachement. Aide : `Build` et `PlanConstruction`
prennent `grantPrefectureId` (`CanPrefectureAid` : elle contient la commune, siège bâti). `ExileConditions` ne compte que les
préfectures au siège bâti. Lecture : `PrefectureView` (`Staffing`, `Fund`, `Residents`, `MonthlyGrant`),
`GameView.PrefecturesAiding`. Affichage : section Interface. Tests `PrefectureFundTests`,
`ExtensionTests`. Même règle pour les
bâtiments : `EntityLoad.ReportedCharge` = sa charge hors population + (1 − postes pourvus) × 90 % de celle que transmettent
ses entités ; siège vide, tout remonte, plus son propre siège.
Organismes (décidé et codé le 27 décembre 2026, énergie seulement ; aucun au départ) : `Structure` de type `Organization`
(parent = l'entité créatrice, emplois = cadres de direction) + état `Organization` (`World.Organizations`, même identifiant :
`OrganizationSettings`, `OrganizationFund`, ventes, couverture, décisions). Un bâtiment confié porte `Structure.OrganizationId`
et garde parent, propriétaire et stock ; `World.CompanyFundOf(Structure)` rend alors la caisse de l'organisme, que `Supply.PayerOf`
et `WorkDay` utilisent pour un bâtiment public. Ses postes passent en `JobsSetByPlayer` (les licenciements n'y touchent plus) et
`UpdateBuilding` garde ses postes et son combustible ; `World.UpdateStructure` le retire s'il n'est plus public. Règles pures :
`Domain/Politics/Organization.cs`. Actions, argent et mois : `Simulation.Organizations.cs` (`TryCreateOrganization`,
`AddToOrganization`, `RemoveFromOrganization`, `SetOrganizationSettings`, `DissolveOrganization` ; `RunOrganizationsMonthly` après
les dotations : surplus au 1er janvier, budget, décisions). Caisse plafonnée (`Organization.FundCeiling` : 3 × `MonthlySpending`,
au moins un mois de budget) : `PayOrganizationBudget` ne verse que ce qui manque, `ReturnSurplus` rend ce qui dépasse. Ventes : `PayOrganizationSales` partage `Market.EarnedWith` selon la
production du jour, avant `CollectEarnings` ; `World.MonthlySalesOf` relève celles de tous les bâtiments publics. Budget proposé : `Simulation.SuggestedOrganizationBudget`
(postes de `PostsNeeded` par saison, sans refaire les réserves, + 10 % − ventes), lu par `PlanOrganization` selon l'objectif.
Décisions : `Simulation.Organizations.Energy.cs` (combustible, puis chantier, puis postes ; seuils en constantes de ce fichier).
Argent compté : `SetPosts` paie l'eau, puis `PostsNeeded(minimum: true)` (besoins jusqu'au mois suivant, stock compris), puis marge et
réserves ; `Blocked` seulement sous ce minimum. Avant le premier jour, `WorkersOrPosts` remplace `World.Workers`, encore vide.
Priorité en cas de manque : `EnergyServiceRank` passé à `Energy.RunDaily`. Charge : `EntityLoad.OrganizedBuildings` et
`Organizations`. Réglages `extensionOrganizedWeight`, `organization*`. Lecture : `GameView.Organizations.cs`. Affichage : section Interface
(`notes/note-interface-organismes.md`). Tests `OrganizationTests`. Sans organisme, la référence ne change pas.
Lois sur l'énergie (décidé et codé le 27 décembre 2026 ; domaine `energie` de `lois.json`, 4 briques, 5 modèles) :
`AppliedLaws.BannedFuel`, `AvoidedFuel`, `FreeWaterPayerId`, `FreeWaterShare`, `HousingFirst`, posés par `LawBook.RulesFor`. Combustible utilisé : `Energy.FuelOf`
(jamais `HeatingProductId` seul, qui reste le choix). Trois positions : `BrickDefinition.Middle` nomme celle du milieu
(0,5 = à éviter). Un combustible à éviter sert de secours (`Energy.BackupFuelOf`, relevé `World.BackupHeatingShares`) ;
`Simulation.AddBackupHeating` l'ajoute aux besoins, sinon la mine fermerait. Eau gratuite : `Supply.Acquire(sponsored:)`, payée par le niveau de
`LawBook.DecidingLaw` (caisse de la commune, sinon trésor sous `TreasuryFlow.FreeWater`) ; relevé `World.FreeWaterPaid`. Priorité :
`EnergyServiceRank`. Interdire les deux combustibles à un même bâtiment : `LawVoteOutcome.NoFuelLeft`. Estimation avant le vote :
`Simulation.EnergyLaws.cs` (`EnergyImpactOf` ; `UncoveredNow` : le manque d'avant la loi, secours déduit) ; lecture : `GameView.EnergyRulesOf`. Tests `EnergyLawTests`.
Éducation (décidé et codé le 27 décembre 2026) : places ouvertes = `EnergyEffectOf` × `World.SchoolStaffingOf` (postes pourvus sur
`JobCapacity`) ; `Education.MaxPointsOf` plafonne les points (`TransitionEducationStockYears`, clé `PassageEducationReserve` du tableur, à
régénérer). Organisme : `Simulation.Organizations.Education.cs` ; `SchoolPostsNeeded` (postes par commune et niveau, moindre salaire
d'abord), `PromotionsWanted` (limite, ou emplois libres), `PayStaffInPlace` (salaires jusqu'au mois suivant). Partagés avec l'énergie :
`OpenPosts` (minimum, puis le reste) et `BuildFirstPossible`. Objectifs et priorités par domaine : `Organizations.ObjectivesFor`,
`PrioritiesFor` ; un réglage d'un autre domaine est remplacé par celui par défaut. Tests `EducationOrganizationTests`.
Chauffage (décidé et codé le 27 décembre 2026) : `ChooseFuels` sert à tous les domaines, `PreferredHeating` donne le combustible préféré
(l'objectif pour l'énergie, `OrganizationSettings.Heating` sinon). `_promisedFuel`, vidé chaque mois, évite que deux organismes
comptent le même stock.
Combustible payé (décidé et codé le 27 décembre 2026) : `Energy.RunDaily` passe `paysOwn` à `Supply.Acquire` pour les bâtiments publics ; le
combustible de leur propriétaire s'achète au prix du marché, au prorata des vendeurs, puis dans ce qu'il garde hors vente. Les matières des
ateliers, l'eau et les outils ne changent pas. Budget proposé : `MonthlyFuelCostOf` en plus ; `FuelBillOf` dans l'argent du premier mois ;
`OpenPosts` réserve le combustible du mois (au plus `MaxHeatingShare` de son argent).
Usure et régénération des terres (décidé et codé le 28 décembre 2026) : `LandLedger` (`Demos.Domain/Map`) garde l'état par carré de `landCellSize` km (1), à part pour
`foret` et `fertile` (les gisements ne s'usent pas) ; un carré absent est à 100 %. `World.Land.cs` : `LandCellsOf` (carrés à moins de `zoneRadius` dans les zones
exploitées), `LandStateOf` (leur moyenne ; 1 sans terre), `ExploitedLands`. Chaque jour, `RunLandDaily` (après `AdvanceMoves`) : usure `landYearlyWear` × part occupée
(emplois posés ÷ possibles, 1 au plus, chantiers non comptés, postes fermés comptés), plancher `landFloor`, repos `landYearlyRest` ; un carré partagé suit la terre la plus
occupée, sans addition. `Simulation.RegenerateLand` (null = lancé, sinon la raison du refus) : `landRegenerationCost` au pôle EC par `TrySpendOnCredit`, même déjà en dette ;
refusée sur une terre intacte ou si une autre régénération touche un de ses carrés ; elle tient au lieu, même si le bâtiment part.
- L'état entre par `WorkEffectOf` (journée de travail et Service commun), `Privatization.DailyProfitOf` (prix de vente et de rachat) et `OutputPerPost` des organismes.
  Ne le suivent pas : les prix du tableur (terre intacte), `Layoffs`, les besoins des lignes et `GameView.ProductionChain`, qui ignorent déjà les outils.
- Écran : `GameView.Lands` / `LandOf`, `LandText`, section « Terre exploitée » de `BuildingsPage`, noms de la carte (filtre « Production et transport », en zoomant),
  `AlertKind.WornLand` (`landAlertThreshold` 0,8, `landCriticalThreshold` 0,6). Tests `LandLedgerTests`, `LandWearTests`, `LandTextTests`.
- Simulé sur 10 ans, avec et sans usure : terres à 85-86 % ; blé 5 095 par jour au lieu de 6 000 la 10e année ; stock de blé vide dès la 4e année au lieu de 45 000 environ ;
  besoins couverts à 69 % au lieu de 71 % ; trésor presque égal (119 763 contre 120 997). Bois : 11 par jour au lieu de 41. L'usure seule ferait −15 % ; le reste vient des postes du camp de bûcheron
  (35 au lieu de 104). Dans les deux cas il ferme des postes pour bois invendu (années 4 à 7) ; avec l'usure, la caisse de la commune, presque vide, ne paie plus tous les
  salaires et il n'en rouvre pas. Deux régénérations l'an 7 (ferme et camp, 20 points EC à crédit ; le champ de lin profite en partie de la première) ramène le blé à 5 788 mais n'aide ni le bois (2 par jour) ni les besoins (61 %).
  Au rythme du départ, première alerte vers la 14e année.
Service commun (décidé et codé le 27 décembre 2026, moteur et interface) : `CommonService` (`Enroll` après `Employment.Assign`,
`Distribute` avant `Consumption`, `PlanJobs` au 1er du mois) et `CommonServiceHousing`, appelés par `Simulation.CommonService.cs`. Lois :
`LawBook.CommonServiceOf(commune)` ; il faut les deux briques (`service-commun` et `distribution-gratuite` > 0), sinon rien ne change ; la caisse de la
commune paie les achats, puis le trésor (`TreasuryFlow.CommonService`) si l'État ou une préfecture a voté la loi (`SharedPurse`). Membres d'un groupe : tous sauf les emplois de SCOP et du privé ; la
richesse reste commune au groupe, salariés compris. Salaire 0 par `AppliedLaws.CommonService`. `PlanJobs` ne touche ni les postes fixés, ni les bâtiments
sans production, ni ce qui sert aux chantiers (famille Construction, pierre, charrettes) ; un service compte tous les habitants. Passages : les membres
ne bougent que par manque de biens (`PlanCommonServiceMoves`), pas par la pollution, l'école ou le travail. Surplus : `World.SetCommonServiceSurplus`
(clés `ServiceCommunSurplus` et `ServiceCommunSurplusMax` du tableur). Relevé `World.CommonServiceDays`. Comparaison : commande
`service-commun [années]` de `Demos.Equilibrage`. Tests `CommonServiceTests`.
Règle en bref : les travailleurs du public et les sans-emploi de tous les rangs se partagent le travail public et reçoivent biens et services
gratuits à la place du salaire et de l'allocation, la même part pour tous (besoins d'un ouvrier), logements publics gratuits et prioritaires. L'État
produit selon les besoins, plus un surplus choisi (0 à 50 %, proposition), et achète le reste ; SCOP et privé gardent le marché. Un membre n'est
pas compté comme chômeur ; en cas de manque, partage au prorata, nourriture d'abord. Simulé sur 3 ans : pas de famine, mais avec le pain acheté l'État
n'a plus de réserve, et avec le pain public des logements manquent.
Fonder une commune avec l'aide d'autres (décidé et codé le 28 décembre 2026) : `Simulation.Founding.cs` (`TryFoundCommune`, `PlanFounding` : qui paie
quoi, sans rien dépenser ; `FoundingProblem` : la raison d'un refus, pour la règle et l'écran ; `FoundingLimitsOf`). L'État paie tout par défaut :
dotation au poste Investissements, matériaux de son stock, puis achetés au poste Chantiers dans les communes qui échangent ou associées.
Des communes associées, au choix (`FoundingPartner`), apportent de l'argent (`foundingPartnerMaxShare`, 25 % de leur caisse au plus, proposition), des
matériaux de leur réserve et des sans-emploi du pôle de la charte (`Settlement`, 300 au plus), qui arrivent à la fin du camp de base
(`SettlersArrived`). Loi d'extension et défrichement lus au niveau de l'État. Poste Investissements gardé à 50 000 par an (décidé). Constaté : sans
rien y bâtir, la commune neuve a sa caisse vide en 2 à 5 mois. Page Création d'entité politique ; tests `FoundingProblemTests`.
Lectures de stock : `ResourceReadingsTests` vérifie que celles de `GameView` concordent ; `ProductionStatsTableTests`, le tableau des Statistiques.
Interface (27 décembre 2026) : Économie → Service commun (`CommonServicePage`, textes testés dans `CommonServiceText`, actions dans
`PlayerDesk.CommonService.cs`, lecture par `GameView.CommonServices`) : un curseur de surplus par entité qui a voté la loi, membres, part
reçue, achats, manque et caisse par commune, alerte sous 95 % servis (`CommonServiceDay.Unfunded` : le manque faute d'argent), et un
bouton qui prépare la loi au niveau choisi. La fiche d'un bâtiment dit que ses postes suivent les besoins. Essai
`--verifier-service-commun <dossier>` (avec une fenêtre, 7 captures).

## Carte & Géographie : état actuel (résumé)

- Données produites dans `game/data/cartes/<nom>/carte.json` (`VectorMapDefinition` dans `src/Demos.Domain/Map/MapVectorData.cs`) :
  carte vectorielle continue (3 600 × 2 250 unités de 100 m, soit 360 × 225 km), 1 567 contours d'isohypses Marching Squares, 17 cours d'eau thalweg (`AllRivers`), 150 biomes naturels avec trous polygonaux intérieurs (`Biomes` et `Forests`), 66 gisements de sol (`ResourceZones`, `Resources`), communes et toponymie.
- Le moteur Godot affiche la carte vectorielle IGN Pastel au centre de l'écran (`game/scripts/Map/MapCanvas.cs`, `game/scripts/Hud.cs` et menu Carte `game/scripts/MainMenu.cs`) :
  - Enveloppes départementales continues des préfectures fusionnées dynamiquement sans grille (`Geometry2D.MergePolygons`).
  - Liaisons administratives pointillées (`DrawDashedLine`) reliant chaque commune membre au chef-lieu de préfecture.
  - Blason rond de chaque commune, dans toutes les vues (19 novembre 2026, `Map/Layers/CommuneBlason.cs`, dessiné avec
    les écritures, au-dessus des bâtiments) : champ en deux émaux (un métal, une couleur, `MapPalette.HeraldicMetals` /
    `HeraldicColours`) et partage (coupé, parti, tranché, écartelé) tirés du nom ; figure selon le produit le plus
    fabriqué en valeur depuis le début (épi, arbre, tour, marteau, goutte, flamme ; étoile sans production), relue une
    fois par jour ; bordure or pour la capitale, pourpre pour un chef-lieu, argent sinon. Remplace les anciens sceaux.
  - Une vue de base, Monde, et des filtres qu'on superpose (`MapFilters`, cases à cocher du menu Carte, légende qui
    suit) : Géographie physique, Biomes, Ressources minières et sols, Politique, Production et transport. Dessin en
    calques, un par fichier, dans `game/scripts/Map/Layers/` (lacs : `LakesLayer.cs`, eau à plat au-dessus du relief, 24 novembre 2026) (plan : `notes/plan-refonte-carte.md`, à côté du dépôt).
- Calculs géographiques branchés dans la simulation :
  - Terme de distance administrative dans `src/Demos.Domain/Politics/Extension.cs` via `AdministrativeDistance.cs` (200 km par point de charge, réglage `extensionDistancePerLoad`).
  - Pertes de transport dans `Trade.cs` (5 % à 60 %, réglages `transport…`) et dispersion de pollution dans `Pollution.cs` (part ÷ (1 + (d ÷ 25 km)²)) via `GeographicEconomics.cs`.
  - Coordonnées géographiques exposées dans `GameView.cs` (`CommunePositions()`, `CommunePosition(id)`).
- Bâtiments d'extraction posés sur la carte (décidé le 10 novembre 2026) : sur une zone qui convient, à 20 km de la
  commune au plus (`extractionMaxDistance`) ; règle dans `Map/ExtractionSites.cs`, mode placement dans
  `game/scripts/Map/MapCanvas.Placement.cs` (Communes → Construire ouvre la carte). Sur la carte (29 novembre 2026,
  `ProductionLayer`) : de près (zoom 0,9 et plus), un médaillon avec le logo du type (`IconRegistry.GetBuildingIcon`),
  liseré clair puis couleur de la zone ; logo pâli et liseré en pointillé en chantier, pâli avec une flèche orange en
  déménagement (`MapData.ExtractionBuildings` → `ExtractionBuildingInfo`, `GameView.Moves`) ; de loin, le disque coloré.
- Échelle (décidé le 12 novembre 2026, remplace la « lieue ») : une unité de carte vaut 100 m (`Map/MapScale.cs`), la
  carte fait 360 × 225 km. Les règles et les réglages de distance sont **en km** (`equilibrage.json`, tableur) ; les
  coordonnées restent en unités et sont converties par `MapScale` (`KmBetween`, `ToKm`, `ToUnits`, `Format`). Ne plus
  écrire « lieue ». Ressorts : commune 8 km, préfecture 40 km autour du chef-lieu (`communeJurisdictionRadius`,
  `prefectureJurisdictionRadius`). Maisons et arbres presque à l'échelle (les arbres sont devenus une canopée peinte le 24 novembre 2026) (tailles dans `MapPalette`). Barre
  d'échelle : `game/scripts/Map/MapCanvas.Scale.cs`.
- Tailles des cartes neuves (décidé le 24 novembre 2026, `tools/Demos.Carte/MapSizes.cs`) : département 100 × 60, petit pays
  240 × 150, grand pays 800 × 500, petit continent 1 600 × 1 000 km. Grille du relief : 360 × 230 cases au plus jusqu'à
  360 × 225 km (comme avant), au-delà cases d'1 km au moins et 800 × 500 au plus ; images de relief jamais plus grandes
  que celles de la carte d'origine (`ReliefSettings.For`, pixels de ~900 m pour un continent). Accélérations du même jour
  (`ContourExtractor`) : segments reliés par carrés d'1 unité au lieu de tout parcourir, courbes en une passe sur la
  grille ; forêts extraites seules (`ZoneMaskGrid.ExtractForests`). Mesures (`--mesurer-tailles`) : île du continent
  17,5 s → 1,2 s ; courbes après un coup de pinceau 2,4 s → 0,08 s (petit pays 0,5 s → 0,03 s). Jeu sur un continent :
  144 images/s, démarrage 14 s (4 s sur la carte d'origine), ~6,5 millions d'arbres (0,8 sur l'origine). Depuis la canopée (même
  jour, `game/scripts/Map/Layers/ForestsLayer.cs`, shader `shaders/carte/foret.gdshader` : couronnes ~160 m, bosquets ~800 m,
  massifs ~4 km, chaque échelle effacée sous 2 à 6 pixels, conifères au-dessus de 900 m ; plus d'arbres posés un par un dans
  `BiomesLayer`) : continent 10 s, origine 4,5 s, ~780 images/s sans plafond sur les deux. Étape 2 (même jour, `ForestTrees.cs`) : de près (zoom 2 et plus, fondu jusqu'à 3), les arbres un par un avec leur ombre,
  par tuiles de 20 × 20 km préparées à la première vue (2 à 7 ms chacune), 48 gardées au plus ; place tirée d'une grille
  commune à toute la carte (mêmes arbres en revenant). Mesure : 15 tuiles, 97 000 arbres, ~790 images/s. Corrigé en passant
  (`MapGeometry.ForestPieceTriangles`, `Subtract`) : une clairière entièrement dans une forêt était remplie comme la forêt
  (Godot rend le contour et le trou comme deux polygones) ; elle est maintenant retirée (aussi pour la teinte des biomes).
- Éditeur de carte : au chargement, il prend le relief de la carte (`relief-altitude.png` s'il est plus récent que
  `carte.json`, sinon `ReliefBuilder`), échantillonné en `Heightmap.FromRelief`. Pentes des biomes en vrais % (seuils
  `ZoneMaskGrid.CliffMinSlope`… : falaise ≥ 8 %, fertile < 10 %, marais < 1 %, désert et plage < 2 % ; 12 novembre 2026).
  Le canevas garde la carte dessinée en image (`MapCanvasControl.DrawMapFromCache`) : toute modification de la carte
  ou du relief doit passer par `SetMap` (ou `NotifyReliefChanged`), sinon l'affichage ne suit pas. Pinceau de relief
  (24 novembre 2026) : la côte n'est recalculée qu'au dessin complet suivant (`_waterDirty`), pas à chaque mouvement ;
  deux dessins complets sont espacés d'au moins la durée du dernier (`RedrawInterval`) ; les biomes sont gardés en image
  (`Rendering/LayerCache.cs`, refaits seulement si la liste des biomes ou la vue change) : ~250 ms → ~80 ms par dessin.
  Fleuves (24 novembre 2026, `Heightmap.Water.cs`) : le tracé (`SimulateSpontaneousRiver`) prend le chemin qui creuse le
  moins (décidé le 24 novembre 2026) : réseau d'écoulement par remplissage par priorité depuis les sorties (mer, lacs, bord ;
  `Drainage`, gardé tant que le relief et les lacs ne changent pas), chaque case liée à la voisine de plus forte pente sur
  la hauteur d'eau, à pente égale la mer puis un lac puis le bord ; tracé de case en case adouci (Chaikin) puis ondulé (`Meander` : écart 1 km sur le plat, divisé par 1 + pente % ÷ 3, une vague tous les ~17,5 km, propositions ; bouts fixes ; même source, mêmes ondulations), confluence à
  12 unités, arrêt dans un lac. Lacs (même date, `MapEditorForm.Lakes.cs`, outil « Lacs », `LakeData` dans `carte.json`,
  champ `lakes`) : clic dans une cuvette (`FindBasin` : seuil = hauteur à franchir pour rejoindre une vraie sortie), curseur
  de niveau ; au seuil, fleuve de sortie « Sortie du … » (`LakeData.Outlet`) ; bouton « Effacer les lacs » (`ClearAllLakes`, avec leurs sorties, annulable) ; contour par `LakeShape` ; dessin
  `Rendering/LakeRenderer.cs`. Au creusement (`DigRiverThalweg`, paramètre `lakes`), un fleuve qui finit dans un lac garde
  son lit au-dessus du niveau du lac, et la rive d'un lac n'est jamais creusée sous son niveau. Au creusement (`DigRiverThalweg`), le lit visé ne
  remonte jamais vers l'aval et les bosses sont entaillées, la vallée rejoint le terrain en gaussienne. Contrôles dans `--test-sliders` : fleuves d'îles qui ne remontent pas une fois creusés, fleuves de plaine retracés, lacs (`LakesHoldTheirWater`). Le lit creusé descend d'au moins 0,1 m par km (`RiverBedMinSlope`, proposition ; moins si la source est trop basse pour cela) ; une cuvette se vide par son col le plus bas (le creusement l'entaille) ; pour un lac, l'outil Lacs ; un fleuve effacé (la vallée reste) puis retracé suit son lit jusqu'à la mer. Les pinceaux de
  biomes et de gisements recalculent les contours au relâcher seulement. Contours des biomes et gisements
  (`ZoneMaskGrid.ExtractMarchingSquaresLoops`) : la grille est entourée d'un cadre vide, pour qu'une zone qui touche le
  bord de la carte se referme le long du bord (corrigé le 24 novembre 2026 : le contour restait ouvert et la zone
  s'inversait ; test dans `--test-sliders`). La pente au bord de la carte se mesure dans la carte (`ComputeSlope`, 24 novembre 2026 : hors de la carte l'altitude valait 0 m, d'où des falaises le long du bord). Plusieurs cartes (24 novembre 2026, `MapEditorForm.Maps.cs`) : « Ouvrir » (liste des cartes), « Enregistrer » (dans la carte ouverte ; une carte neuve demande un nom), « Enregistrer sous… », « ★ Par défaut » ; chaque enregistrement refait le relief de la carte (`ReliefExport.Run(dossier)`).
- Routes (décidé et codé le 10 novembre 2026, revu le 5 décembre 2026, `src/Demos.Domain/Map/Roads.cs`) : trois niveaux,
  sentier, route, puis plus tard autoroute et voie ferrée. Le trafic d'un mois ouvre un sentier (gratuit, sans entretien, seuil
  `roadTrailTraffic`) ; le joueur en fait une route (`Simulation.UpgradeRoad`, `Simulation.Roads.cs` ; vue `GameView.RoadUpgradeOf`,
  `GameView.Roads.cs`) : chantier de `roadMaterial` (pierre) × `roadMaterialPerKm` (50) par km montée comprise, pris comme pour
  un bâtiment dans la commune qui paie (sinon celle du premier lieu), achats payés par `World.FundOf(payeur)`, durée
  `roadDays` (30) plus le trajet des matériaux ; `World.RoadWorks`, événement `Simulation.RoadCompleted`. Seule une liaison
  entre deux communes devient une route (vers un bâtiment, ni perte ni durée de trajet). Interface : Communes → Transport
  (`TransportPage.RefreshRoads`, bouton « Faire une route », `PlayerDesk.Roads.cs`), clic sur un tracé de la carte
  (`MapCanvas.RoadClicked` → `MainMenu.ShowRoad`), message `EventText.RoadCompleted` ; essais `-- --carte origine --jours 62
  --transport`. Le type de
  bâtiment « Route » a quitté le catalogue ; tracé le moins cher sur la carte d'altitude, sans passer par la mer ni les lacs (`ReliefGrid.SetLakes`, `IsLake`, posés par `PrototypeScenario` ; 24 novembre 2026) (`game/data/cartes/<nom>/relief-*.png`, lue par
  `JsonContentSource.LoadRelief`) ; une route retire 50 % de la perte de transport ; son
  entretien est payé par la plus petite structure qui contient les deux communes (une préfecture avec sa caisse,
  dès que son siège est bâti),
  impayé elle redevient un sentier.
  Chiffres : réglages `road…` de `BalanceSettings` (validés le 11 novembre 2026). Routes des bâtiments (décidé le
  12 novembre 2026) : ce que produit un bâtiment posé sur la carte fait du trafic avec sa commune
  (`Simulation.AddBuildingTraffic`), mêmes seuils, payé par la commune, **sans perte de transport** ; `GameView.TradeFlows`
  ne garde que les paires de communes.
- Fonder une commune (décidé le 12 novembre 2026, `Map/CommuneSites.cs`, `World.CommuneSiteProblem`, contrôlé par
  `TryFoundCommune`) : sur la carte, pas sur l'eau (altitude sous 0) ni sur un lac (« sur un lac », 24 novembre 2026), une falaise ou un glacier, et à 16 km au moins de
  toute autre commune (`communeMinDistance`) ; pas de distance maximale. Légitimité du camp : `baseCampLegitimacyCost` (20).
- Départs d'une carte (décidé le 23 novembre 2026, règles dans `GEMINI.md`, « Terre d'exil ») : `VectorMapDefinition.ExileSites`
  (`ExileSite` : nom et camp, 1 à 3 par carte, champ `exileSites` facultatif de `carte.json`, `AllExileSites`) ; le départ
  riche du bac à sable est la commune de base (`DefaultCommune`). Fiche et verdict dans `Map/StartSites.cs` : `Report`
  (terre fertile et forêt à 8 et 20 km, emplois de ferme et de bûcheron sur la zone la plus proche du ressort, gisement le
  plus proche, côte, fleuve, altitude), `Judge` (`ExileVerdict` jouable, injouable, trop facile ; seuils `ExileThresholds`,
  propositions, pas encore dans le tableur), `PresetProblems` (le départ préréglé tient-il : chaque bâtiment posé comme
  au départ, zones limitées). Éditeur : outil « Départs » (`EditorTool.PlaceStart`, `MapCanvasControl.Starts.cs`,
  `MapEditorForm.Starts.cs` : panneau des fiches à droite, verdict en couleur sur la carte). Une fiche prend ~0,4 s
  (surtout `ExtractionSites.NearestSite`). Pas encore codé : carte au hasard complète (fleuves, gisements, départs
  proposés), tirage de la terre d'exil dans le jeu, passage par la terre vers les gisements.
- Chantiers suivants ouverts :
  - Bonus logistique de transport fluvial le long des 17 cours d'eau navigables.

## Interface Godot : état actuel (résumé)

- Écran « Nouvelle partie » (24 novembre 2026, `NewGameScreen.cs`) : avant la partie, `Main._Ready` le montre ; il liste les
  cartes de `res://data/cartes/` (nom lu en tête de `carte.json`, `MapFiles.NameFromStart`), la carte par défaut choisie
  d'avance et marquée ★ ; « Commencer » (ou double-clic) appelle `Main.StartGame(carte)`, qui crée la partie
  (`JsonContentSource(…, mapName)`) puis l'écran de jeu (`Hud.Init(…, mapName)` → `MapCanvas.Init(view, mapName)`).
  `-- --carte <nom>` en ligne de commande passe l'écran (essais, captures avec `--write-movie`). Depuis le 28 novembre
  2026, l'écran choisit aussi le mode : avec La Promesse (`PromiseWizard` : peuple, Promesse, engagements, lois de l'An I ;
  puis `OathScreen` : recopier, signer, avec `SignaturePad`) ou bac à sable (départ riche ou terre d'exil) ; il donne un
  `NewGameChoice` à `Main.StartGame`, qui montre l'arrivée en exil (`ArrivalText`). Essais : `-- --carte origine --exil
  eg-ec-co` (départ d'exil direct, premier engagement de chaque pôle), `--menu "La Promesse"` (ouvre ce menu),
  `--batiment <id>` (ouvre Unités de production sur ce bâtiment, 29 novembre 2026),   `--assistant` (passe l'écran du mode ; `--assistant promesse` va droit à l'écran de La Promesse).
- La Promesse en jeu (28 novembre 2026) : menu « La Promesse » (`PromisePage` : texte signé `SignedText.Of`, qui pâlit
  par paliers et dont chaque article a son encre ; jauge `GaugeBar` et seuil ; alignement par axe ; blessures ; nom du
  peuple). Avertissement avant un acte qui trahit (`PromiseWarning.Check`, jamais bloquant, « Revenir » en avant) :
  vote d'une loi (`LawCommissionPage`), vente et nationalisation (`BuildingsPage`), pose d'un bâtiment (`ConstructionPage`),
  fondation (`Main.ChooseCommuneSite`). Trahison : message dans la barre du bas (`PromiseBetrayed`). Pacte déchiré :
  `PactTornScreen` (terminer avec un bilan, continuer sans promesse, refonder : `PromiseWizard` sans lois puis
  `OathScreen`) ; actions dans `PlayerDesk.Promise.cs`. Le menu La Promesse n'a pas encore d'icône.
- Menus dans `game/scripts/MainMenu.cs` (Carte, Lois, Structure, Population, Communes, Recherche, Économie, Aide) ; une page
  par fichier (`*Page.cs`) ; `Coming(...)` = entrée grisée « à venir » (pages vides grisées avec leur raison, 22 décembre 2026 : `PageAvailability`). Lecture de la partie par `GameView`
  (`src/Demos.Application/GameView.cs`), **actions du joueur par `PlayerDesk`** (`game/scripts/PlayerDesk.cs`, qui
  appelle `Simulation`) ; textes de partie dans `WorldText.cs`, couleurs et styles dans `UiTheme.cs`.
- Affichage des ressources (8 décembre 2026 ; le lieu de la barre l'a changé le 26 décembre, plus bas) : la barre du haut (`TopBar`) montre le trésor et « Caisse de {commune} »
  (commune du `CommuneFocus`) ; le bouton « Ressources ▾ » ouvre `ResourcesPopup` (commune choisie avec ◀ ▶, caisse,
  trésor, arbre par famille : Produit / État / Commune / Privé et SCOP, rafraîchi toutes les 0,25 s), lu par
  `GameView.CommuneResources` (`CommuneResourcesView`, `ResourceLineView`). Économie → Stocks : colonne « dont
  communes » (`CommuneView.CommuneStock`). Unités de production : section « Propriétaire » (« Passer à l'État » avec son
  coût CO, « Rendre à la commune », `PlayerDesk.SetOwner`) ; Construction : liste « Propriétaire » (la commune par
  défaut). Les carrés de couleur du propriétaire montrent encore tout bâtiment public à la couleur de l'État.
- Commission des lois branchée (12 novembre 2026) : actions dans `PlayerDesk.Laws.cs` (`PlayerDesk` est une classe
  partielle) ; `LawCommissionPage` crée un brouillon depuis un modèle (niveau au choix) ou une loi vierge (éditeur
  libre, décidé le 12 novembre 2026 : `Simulation.DraftBlank`, nom, domaine, niveau), renomme, ajoute ou retire des
  briques (3 au plus, du domaine), choisit leur sujet, règle curseurs et cases « verrouillée », vote, supprime, annule
  un vote ; `CivilCodePage` a « Amender » et « Abroger ». Bulles d'aide des fiches de lois (hérité, bornes, écart,
  verrouillée, pôles, coût…) : textes dans `LawHints.cs`, balise `[hint]` via `SheetText.Hint`.
- Impôts (décidé le 12 novembre 2026) : ils ne se changent que par une loi (domaine Impôts). `SetStateTaxRate` et
  `SetCommuneTaxRate` ne sont volontairement pas branchés ; `RevenuePage` reste en lecture, avec un raccourci
  « Préparer une loi d'impôt » (`PlayerDesk.DraftTaxLaw` : brouillon au niveau de l'entité, brique impôt à 0 %).
- Routes : après chaque bilan (`GameView.RoadChanges`, liste remplacée à chaque bilan), `Main` met les changements dans
  la barre du bas (textes dans `RoadText.cs`) ; Communes → Transport (`TransportPage`) liste les liaisons, le dernier
  bilan et la règle.
- Lois entrées en vigueur : au 1er du mois, `Main` écoute `LawsEnacted` : pause et fenêtre `LawsEnactedDialog` (sans
  « qui accepte, qui rejette » : pas de règle).
- Menu Structure (13 novembre 2026) : « Gestion des entités politiques » (`StructurePage` : arbre, fiche, et
  « Rattacher » sous la fiche d'une commune ou d'une préfecture, `StructurePage.Attach.cs`), « Création d'entité
  politique » (`EntityCreationPage` : Commune ou Préfecture ; remplace `PrefecturesPage` et l'ancienne fenêtre de
  fondation), « Organisme » (`OrganizationPage`, 27 décembre 2026, plus bas).
- Fonder une commune : Structure → Création d'entité politique, formulaire Commune (nom, commune qui paie, charte, coût) ; la légitimité se paie toujours en PO
  (`Simulation.FoundingPole`, `FoundingLegitimacyCostOf` : coût de base × `LawBook.FoundingCostFactor`, brique « Défrichement »), la
  charte se choisit à part ; il faut une loi d'extension (brique « Extension », `LawBook.AllowsExtension`, aussi pour poser un
  bâtiment d'extraction au-delà du ressort de la commune, `World.ExtractionSiteProblem`) — 23 novembre 2026 ; voter une loi peut se
  faire à crédit (`LegitimacyPool.TrySpendOnCredit`, plafond `legitimacyMaxDebt` 100, constante DetteLegitimite) : un pôle en
  dette ne paie rien d'autre (`TrySpend` refuse) ; la légitimité produite par les lois acceptées est un réglage (`legitimacyPerMemberPerDay`
  0,0001, constante LegitimiteParMembre), séparé du taux du coût des lois (`lawCostPerMemberPerDay` 0,001, LoiCoutParMembre) ; la légitimité
  s'use (`LegitimacyPool.Erode`, chaque mois, `legitimacyYearlyErosion` 10 %) ; les coûts fixes suivent la nation
  (`Simulation.NationCostScale` : fonder, rattacher), les habitants regroupés (`PrefectureLegitimacyCostOf`) ou les emplois
  (`BuildingLegitimacyCost` : vendre, nationaliser) ;
  la touche C et le bouton « Camp de base » y mènent (`MainMenu.ShowCommuneCreation`). Puis la carte passe en mode pose
  (`MapCanvas.PlacementRequest`, sans zones, avec `ExclusionRadius` : cercles rouges autour des communes) ;
  `PlayerDesk.FoundCommune` (`PlayerDesk.Communes.cs`) fonde et explique un refus.
- Événements (13 novembre 2026) : `Main` écoute `BuildingCompleted`, `CompaniesNationalizedByLaw`, `SeasonPassed`,
  `YearPassed` (bilan : trésor et habitants depuis le 1er janvier) et le bilan des routes ; les messages d'une même image
  vont ensemble dans la barre du bas (textes dans `EventText.cs` ; le message entier au survol). La charte de fondation
  (`GameView.CharterOf`) s'affiche dans la fiche d'une commune, avec son effet sur les migrations en bulle d'aide.
- Retour au joueur (codé le 16 décembre 2026, Socle « Retour au joueur ») : `Main` range chaque événement en
  `JournalEntry` (date, texte, `EventWeight`, action au clic, `Bar`) par `Note(...)` (`Main.Review.cs`) ; `Hud.Report`
  les met dans `EventJournal` (`Hud.Journal`, 500 au plus) et, les importants, dans `NotificationStack` (en bas à droite,
  4 au plus, 7 s réelles, un clic ouvre le sujet). Menu « Journal » en bas de la colonne de gauche, avant l'Aide, tous deux poussés tout en bas sous un filet pour les séparer des
  menus de jeu (17 décembre 2026 ; avant, un
  bouton de la barre du haut et une fenêtre `JournalPopup`, retirés) : bouton « Journal (n) » (`MainMenu.SetJournalUnread`),
  onglets « Événements » (`JournalPage` : daté, le plus récent en haut, « Voir » ; marqué lu tant qu'il est affiché) et
  « Réglage des messages ». La barre du bas (dernier message,
  bouton « Camp de base ») est retirée le 16 décembre 2026 : `Hud.ShowMessage` (résultat d'une action menu fermé : pose sur
  la carte, fondation, placement annulé, refondation) donne une notification neutre (`EventWeight.Action`), hors du journal ;
  la touche C ouvre toujours la création de commune. Pour que la barre du haut tienne en 1600 px avec le journal, la
  légitimité y est compacte : ni le mot « Légitimité » ni le code du pôle (insigne et chiffre ; code et nom dans la bulle). Importants : chantier terminé (ouvre le bâtiment, centre la carte, le fait pulser :
  `Main.ShowBuilding`), trahison, nationalisation par la loi, Athanor et étapes du Grand Œuvre, fin de mois, bilan de l'année.
  Chantier lancé : `Main.NoteNewConstructionSites` compare `GameView.ConstructionSites()` d'une image à l'autre (journal ; le
  détail des matériaux est dans la notification de l'action). Fin de mois : `PeriodSnapshot` (trésor, caisses, habitants, emplois, chômeurs,
  adhésion, légitimité, jauge) relevé au 1er du mois, texte `ReviewText.MonthEnded` (caisse de la commune du menu Communes),
  sans pause. Fin d'année : `YearPassed` lève un drapeau, le bilan vient après celui du mois (`Main.ReviewPeriods`), met en
  pause et ouvre `YearReviewDialog` (début et fin de l'année, écart en vert ou rouge, boutons Budget, Population, Légitimité,
  La Promesse). Les relevés de départ se reprennent après la première journée (avant, ni emplois ni adhésion). Journée jouée
  factorisée dans `Main.PlayDay` (aussi pour `--jours <n>`, qui déclenche donc notifications et bilan : `--jours 366`
  montre le bilan de l'an 1900). Carte : `ConstructionSiteView.WorkDays`/`Progress`, arc doré et « (chantier, 12 j) » dans
  `ProductionLayer` (bâtiments posés seulement) ; `MapCanvas.Pulse.cs` (`Pulse`, `CenterOnStructure`).
- Lecture de la nation, étape 1 (codé le 16 décembre 2026, Socle « Lecture de la nation » ; alertes et modes décidés le
  même jour). **Tendances** : `TrendHistory` (`TopBar.Trends`, relevé par `Main.PlayDay` et au début de la partie, gardé
  30 jours) donne l'écart de chaque chiffre avec le plus ancien relevé ; `TopBar` met une flèche (`UiTheme.TrendArrow`,
  `ShowTrend` : ▲ vert, ▼ rouge, – stable sous 1 % et une demi-unité, `TrendText.DirectionOf`) après le trésor, la caisse,
  les habitants (nouveaux, icône du menu Population) et chaque pôle, et l'écart dans la bulle (`TrendText`), recalculés une
  fois par jour, au changement de commune ou à un mouvement du trésor en pause. Le mot « Trésor » ne s'écrit que sans
  icône ; la barre demande 1 527 px. **Détail du trésor** : `World.Treasury` est un `LedgerTreasury` (Demos.Application,
  `TreasuryLedger.cs`) qui note chaque mouvement sous un motif (`TreasuryFlow`) dans `TreasuryLedger` (30 jours, rien avant
  la première journée) ; `Simulation` ouvre le motif par `Counting` (`using`) : bâtiments de l'État pour toute la journée
  de travail (salaires, matières, lignes, énergie, outils, charrettes, loyers, école), impôts, allocation chômage, puis
  « Autres » ; ventes de l'État, TVA et vente de bâtiment par `Under(flow)` ; chaque enveloppe du budget
  (`World.EnvelopeOf`) passe par `Treasury.Under(TreasuryLedger.FlowOf(item))`. Lecture : `GameView.TreasuryFlows()`
  (`TreasuryFlowsView`). Sans effet sur la partie (référence 3 ans inchangée : 118 891) ; test
  `TreasuryLedgerTests` (entrées − sorties = écart du trésor). **État de la nation** : `NationStatus` (lecture seule)
  donne les alertes (`NationAlert`, clé stable, `StatusLink`) et les lignes du suivi (`TrackedItem`, `TrackedSection`) ;
  textes dans `StatusText`. Alertes : faim (`NeedCells[("Food", null)].Coverage` sous `HungerThreshold` 0,8, proposition)
  → Communes → Habitants ; caisse de commune ≤ 0 → Économie → Budget ; ligne `MissingLogistics` → Unités de production du
  client ; pôle sous 0 → Population → Légitimité ; jauge sous `RuptureThreshold` → La Promesse. `AlertBadges` (remplacé le 17 décembre 2026 par l'onglet « Alertes », voir « Coin de la carte » plus bas ; avant : par-dessus la
  carte en haut à droite, remplace le 16 décembre 2026 la bande de textes `AlertStrip` : un logo par sorte `AlertKind` sur
  une pastille `UiTheme.AlertBadge`, nombre de cas, bulle `StatusText.KindSummary` au survol, au clic une `PopupPanel`
  avec chaque cas et « Voir », pulsation quand un cas apparaît, rien quand tout va bien ; logos : pain, trésor,
  logistique, insigne du pôle le plus endetté, « § » provisoire pour la jauge faute d'icône de La Promesse), `TrackerPanel` (coin en haut à droite
  de la carte, par-dessus : une ligne avec les logos d'alerte (`AddBeside`, bulle de détail sous le logo) puis le bouton
  « Suivi » `Tab`, toujours dans le coin ; la liste se déroule dessous dans un tiroir `_drawer` dont la hauteur glisse de
  0 à celle de la liste en 0,22 s, style `UiTheme.TrackerOverlay` ; la carte garde toute sa largeur ; la liste reste
  visible menu ouvert (17 décembre 2026) ; bouton « Suivi ▾ » replié, « Suivi ▴ » déplié ; sur une carte étroite, `Hud.PlaceCorners` fait passer la barre des modes à la ligne,
  `MapModeBar.FitWidth`, et descend le coin sous elle ; la carte peut descendre à 320 px, `Hud.MapMinWidth`, pour que
  le menu Communes, 1 214 px, tienne en 1 600 px) : chantiers (barre de progression, clic : carte
  centrée et pulsation), lois votées (`VotedLawChanges`), budget voté (`Budget().Pending`), lignes bloquées, échéances
  (1er du mois, bilan de l'année, rallonges, prêts, mois avant la rupture du pacte). `Hud.RefreshStatus` (appelé par `Main`
  à chaque image) relève au plus deux fois par seconde ; `Hud.Open(StatusLink)` ; `MainMenu.OpenTab(menu, titre)` et
  `ShowCommuneTab`. **Modes de carte** : `MapMode`, `MapModes` (noms, bulles, teintes, légendes), `MapModeBar` (en haut à
  gauche de la carte, un seul mode, légende), `MapCanvas.Modes.cs` (`SetMode`, `RefreshMode` : chiffres refaits une fois
  par jour), calque `MapModeLayer` (sous les communes ; ressort coloré `UiTheme.ModeColor` et chiffre écrit ; propriétaire :
  cercle autour des bâtiments posés, anneau des parts par commune, `UiTheme.OwnerColor` avec la couleur de la commune
  `CommuneOwned`). Essai : `-- --mode Chômage`.
- Coin de la carte sans recouvrement (corrigé le 17 décembre 2026). Constaté en 1600 × 900, bac à sable : la barre du haut
  demandait 1 611 px (nom de la commune, grands chiffres), l'écran débordait de 11 px et le coin du suivi sortait à droite ;
  la liste du suivi passait sous les notifications ; la bulle d'une alerte s'ouvrait sur la liste ; liste (250 px) plus
  étroite que la ligne logos + bouton. Correctif : `TopBar.FitCommuneName` (nom de la caisse en « … », largeur = ce qui reste
  dans la fenêtre) ; `OverlayLayout` (`game/scripts`, sans Godot, relié au projet de tests) : `CornerTop`, `ListWidth`,
  `ListBottom` (au-dessus des notifications), `ListHeight` ; `TrackerPanel.ListBottom`/`ShownList`, `Hud.PlaceCorners`.
  Tests `OverlayLayoutTests`. **Panneau à onglets** (décidé et codé le 17 décembre 2026, Socle) : `TrackerPanel` a une ligne
  d'onglets, « Alertes » (bouton au fond `UiTheme.AlertBadge`, dans lequel `AlertBadges` pose un logo de 18 px par sorte et
  le nombre de cas en rouge ; absent sans alerte) puis « Suivi », et un bouton ▴ / ▾ ; le contenu de l'onglet choisi
  (chaque alerte avec son logo de sorte, son texte et « Voir », ou les lignes du suivi) se déroule dessous, visible aussi
  menu ouvert. Les pastilles et leurs bulles (`PopupPanel`) sont retirées. État des onglets dans `TrackerTabs`
  (`game/scripts`, sans Godot, relié aux tests ; `SetAlerts`, `Click`, `ToggleFold`) : sans alerte l'onglet part et le
  suivi revient ; tant que le joueur n'a rien choisi, les premières alertes s'ouvrent seules ; ensuite une nouvelle alerte
  fait seulement pulser l'onglet. Tests `TrackerTabsTests`. Le bouton « Suivi ▾/▴ » de la veille est devenu cet onglet. Essais (`Hud.Check.cs`) : `--essai-suivi` (une alerte de chaque sorte, 14 chantiers),
  `--verifier-coin` (avec une fenêtre, par exemple `--write-movie` ; écrit « ERROR: coin de la carte … » pour chaque
  recouvrement ; sans effet en `--headless`, où la vue fait 64 px).
- Lecture de la nation, fin de l'étape 1 (décidé et codé le 17 décembre 2026, Socle ; choix de l'utilisateur : comparatif
  « essentiel + politique », six catégories de messages à trois choix, glossaire avec bulles, pas de mode trafic). Rien de
  la partie n'y change (simulation 3 ans identique : 118 891, 5 319).
  **Glossaire** : `GlossaryText` (sans Godot, relié aux tests) garde les mots (`GlossaryEntry` : identifiant, mot,
  définition, mots voisins), repris du glossaire du Socle pour ceux qui y sont (légitimité, adhésion, besoin, classe…),
  écrits d'après les règles pour les autres (caisse, charte, chômage, jauge, pôle, préfecture, La Promesse, SCOP, trésor).
  `GlossaryText.Link(texte, id)` = `[url=glossaire:id][hint=…]` (définition au survol) ; `SheetText.Section(titre, bulle,
  id)` lie un titre de section (Population → Besoins, Groupes, vue d'ensemble ; Légitimité) ; `GlossaryText.Tooltip(id)`
  ajoute la définition, coupée en lignes de 60 caractères, aux bulles ordinaires (trésor, caisse, pôles, Ressources de la
  barre du haut ; en-têtes du comparatif). Un clic sur un lien dans un `HintText` lève `HintText.GlossaryRequested`, que
  `Hud` envoie à `MainMenu.ShowGlossary(id)` : Aide → Glossaire (`GlossaryPage` : liste à gauche, fiche à droite, mots
  voisins en liens). **Messages** : `MessageSettings` (`MessageCategory` : chantiers, lois et budget, routes, La Promesse et
  Grand Œuvre, bilans, résultat des actions ; `MessageChoice` : `NotifyAndJournal`, `JournalOnly`, `Nothing` ; routes en
  journal seul par défaut, le reste en notification + journal ; pour la partie seulement), page Journal → Réglage des
  messages (`MessageSettingsPage` ; d'abord dans Aide). `JournalEntry` porte `Category` et `AlreadyShown` (chantier lancé : déjà dit par l'action) ;
  `Main.Note(catégorie, …)` ; `Hud.Deliver` suit `MessageSettings.Route`. Changements : les événements ordinaires d'une
  catégorie en « Notification + Journal » (saison, bâtiment déplacé, épreuve) s'affichent aussi en notification, et le
  résultat d'une action va aussi au journal ; le bilan de l'année garde sa pause et sa fenêtre. **Comparatif** : Population →
  Comparatif des communes (`CommuneComparisonPage`, un `Tree` : ★, commune, habitants et écart sur 30 jours, chômage,
  besoins, logements libres, caisse, impôt, stock en %, adhésion, pôle principal = celui qui tire le plus de légitimité de la
  commune sur le registre de 30 jours ; tri au clic sur l'en-tête, un second clic inverse ; double-clic → menu Communes) ;
  calcul dans `CommuneComparison.Rows`/`Sort` (sans Godot), textes dans `ComparisonText`. `TrendHistory` relève aussi les
  habitants de chaque commune (`CommuneResidentsChange`). **Communes épinglées** : `CommunePins` (`MainMenu.Pins`), en tête
  du comparatif quel que soit le tri et dans l'onglet « Suivi » (`TrackedSection.PinnedCommunes`, en tête ;
  `NationStatus.Tracked(view, pins)`), clic → Communes → Habitants. Le comparatif est dans Population et non dans Communes :
  le menu Communes a déjà plus d'onglets que sa largeur (Légitimité y est caché derrière les flèches en 1600 px). Tests
  `LectureNationTests`. Essais : `--menu <menu> --onglet <titre>`, `--epingler` (la première commune), `--glossaire <mot>`.
- Lecture de la nation, étape 2 : tableau politique (décidé et codé le 17 décembre 2026, Socle ; choix de l'utilisateur :
  budget et trésor, besoins, vue par commune ; les quatre liens proposés ; Lois → Tableau politique, premier onglet, sans
  raccourci ; survol qui éclaire, clic qui garde). Lecture seule, rien de la partie n'y change (simulation 3 ans identique :
  98 130 / 116 698 / 118 891, 5 319). **Lecture** : `GameView.PoliticalBoard(communeId?)` (`GameView.PoliticalBoard.cs`)
  bâtit `PoliticalBoardView` à partir des lectures existantes seulement : `Laws()` ou `LawsApplyingTo(commune)`
  (`BoardLawView`, efficacité `LawEfficiencyIn` dans une commune, 1 pour la nation), groupes locaux réunis par nom de
  classe comme Population → Groupes et attentes (`BoardGroupView` : membres, adhésion et besoins pondérés, besoin le moins
  couvert), `LegitimacyOf` et `LegitimacyLedger` (`BoardPoleView` : stock de la nation, produit sur les jours gardés et le
  dernier jour, filtré par commune), besoins (`BoardNeedView` : groupes qui l'ont et groupes en manque, `Short`, sous `GameView.FullCoverage` 0,999 ; pas de moyenne de la population, changé le 17 décembre 2026 à la demande de l'utilisateur ; part couverte de chaque groupe dans `BoardGroupView.Needs`, moyenne de ses groupes locaux),
  `Budget()` (`BoardBudgetView`) et `TreasuryFlows()` (`BoardTreasuryView`, avec la caisse de la commune). Liens
  `BoardLinkView` (clés `BoardNode` : `loi:`, `groupe:`, `pole:`, `besoin:`, `budget:`, `tresor`) : `LawGroup` (valeur =
  poids jugé `LawStanceView.Weight` × membres, part acceptée pondérée), `LawPole` et `GroupPole` (légitimité du relevé,
  30 jours), `GroupNeed` (chaque besoin de chaque groupe, part couverte pour ce groupe), `BudgetPole` (`BudgetItems.PoleOf`, le pôle qui paie la hausse au
  vote). Tests `PoliticalBoardTests` (lois, membres et pôles repris, chaque lien entre deux éléments, légitimité égale au
  relevé, jugement d'un groupe, pôle du budget, vue d'une commune, commune inconnue). **Interface** : `PoliticalBoardPage`
  (choix « Toute la nation » ou une commune en `OptionButton`, dessin, légende, fiche `RichTextLabel` de 136 px et « Voir »,
  qui ouvre Code civil, Groupes et attentes, Légitimité, Besoins ou Budget par `MainMenu.OpenTab`, différé ; tableau refait
  au changement de jour, de commune ou du nombre de lois), `PoliticalBoardCanvas` (Godot dessine quatre colonnes : lois
  rangées par domaine à 25 % de la largeur, groupes à 31 %, pôles puis besoins à 65 %, budget puis trésor à 85 % ; hauteur
  des lignes ajustée au nombre ; liens en courbes de Bézier, pâles par défaut, seuls ceux de l'élément actif vifs ;
  épaisseur selon la valeur dans sa sorte ; budget → pôle en pointillés ; bulle `PoliticalBoardText.Tooltip` ; pointes de
  flèche, `Arrowhead`, ajoutées le 17 décembre 2026 : de ce qui agit vers ce qui en reçoit l'effet, loi → groupe, loi →
  pôle, groupe → pôle, et du pôle vers le poste du budget dont il paie la hausse ; groupe – besoin sans flèche, simple
  indication ; liens vers les besoins rouges sous `NationStatus.HungerThreshold`, orange sous 100 %, verts sinon, tracés hors
  survol seulement s'il y a manque ; case d'un besoin : « 2/3 » groupes en manque, ou la part du groupe survolé ou choisi),
  `PoliticalBoardText` (textes, fiche, destination de « Voir »). Essai : `-- --menu Lois --onglet "Tableau politique"
  --tableau pole:CO` (choisit un élément à la première ouverture). Vérifié en 1600 × 900 (bac à sable, 30 jours : rien
  choisi, un groupe, le pôle CO).
- Tableau politique, bâtiments (17 décembre 2026, choix de l'utilisateur) : tous les bâtiments de la nation ou de la
  commune, chantiers en cours compris (catégorie `GameView.SitesCategory`, sans type : `OtherCategory`), une case par
  catégorie sous les groupes (`GameView.PoliticalBoard.Buildings.cs` : `BoardCategoryView`, `BoardBuildingView`,
  `BoardOwner`). Quatre liens de plus : `GroupBuilding` (membres du groupe qui y travaillent, `Workplaces`),
  `BuildingNeed` (production du dernier jour pour le besoin de son produit), `BuildingFund` (bâtiment public de l'État →
  trésor, communal → nouvelle case `BoardNode.CommuneFunds`, « Caisses des communes » ou « Caisse de … » ; privé et
  SCOP sans lien), `LawBuilding` (briques d'une loi qui visent le bâtiment, là où la loi s'applique : `LawBook.Targets`,
  ou un sujet de rang pour un bâtiment qui emploie ; seulement les briques qui ont un sens pour lui, liste
  `BuildingBricks`). `PoliticalBoardView.Links` réunit les bâtiments par catégorie (pour une loi : nombre de bâtiments
  visés) ; `BuildingLinks` garde les liens bâtiment par bâtiment, que `LinksOf` donne pour une clé `batiment:`. Dans
  chaque case, un `OptionButton` (« Tous (N) » puis les bâtiments) : un bâtiment choisi prend la place de sa catégorie
  (`PoliticalBoardCanvas.ShownLinks`, `CategoryKey`). Lien groupe → bâtiment en bleu par la droite de la colonne
  (`SideCurve`) ; loi → bâtiment et caisse du propriétaire (pointillés, sans flèche) seulement au survol ou au choix.
  « Voir » ouvre Communes → Unités de production. Essai `--tableau categorie:Production` ou `batiment:boulangerie`.
- Schéma de la nation (17 décembre 2026, choix de l'utilisateur) : le tableau sort du menu Lois et devient un menu à lui
  seul, juste sous Carte (`MainMenu.NationSchemeMenu`), en plein écran : `Menu.Full` cache la carte (`SetWide(wide, full)`,
  `_map.Visible`) tant qu'il est ouvert. Pas encore d'icône pour son bouton. Cases un peu plus hautes (pôles 30, budget 42,
  catégories jusqu'à 30, besoins jusqu'à 28). Essai : `-- --menu "Schéma de la nation" --tableau groupe:Ouvriers…`.
- Schéma de la nation, cercle et zoom (17 décembre 2026, choix de l'utilisateur) : boutons « Cercle | Colonnes » et « Zoom »
  en haut (`PoliticalBoardCanvas.Layout`, `BoardLayout`, `Zoom` ; dessin dans `PoliticalBoardCanvas.Circle.cs`). Cercle (par
  défaut) : six secteurs teintés dans l'ordre Lois, Groupes, Bâtiments, Besoins, Économie, Pôles (les sortes qui se lient
  le plus sont voisines), une pastille par élément sur une ellipse à pas d'angle égaux (serrées sur les côtés, écartées en
  haut et en bas), nom vers l'extérieur (en haut et en bas, un sur deux un cran plus loin), liens en cordes (Bézier tirée
  vers le centre), très pâles hors survol. Zoom : l'élément choisi au centre, ses voisins à intervalles égaux le long d'une
  ellipse (`AlongEllipse`), chaque case aussi large que ses voisines le permettent, avec le chiffre du lien
  (`PoliticalBoardText.LinkFigure`) ; un clic sur un voisin le met au centre. Hors colonnes, le bâtiment d'une catégorie se
  choisit dans un menu sous le schéma (`PoliticalBoardPage.UpdateBuildingMenu`, `PoliticalBoardCanvas.ChooseBuilding`).
  Couleur et flèche d'un lien communes aux trois vues (`LinkColor`, `DrawArrow`). Essais : `--disposition colonnes`, `--zoom`.
- Menus rangés par domaine (21 décembre 2026, choix de l'utilisateur, « rangement 2 » de l'analyse des interfaces) :
  `MainMenu` refait. `Menu(Title, Pages, Wide, Full, Shortcut)` et `Page(Title, Create, Commune, Key)` ; colonne de 270 px
  dans un `ScrollContainer` : Schéma de la nation (`Full`, sans raccourci), Politique (P), Société (S), Économie (E), Savoir
  (R), puis Journal (J) et Aide (F1) en bas. Le domaine ouvert se déplie (un seul à la fois) : ses pages en petits boutons
  (28 px, icône de `GetTabIcon` ou carré transparent `NoIcon`), celles de la commune après la légende « Commune choisie »
  (`Commune: true` : barre ◀ commune ▶ au-dessus de la page, carte centrée sur la commune). Une page par clic, sans
  barre d'onglets ; titre « Domaine › page ». Les pages déjà bâties du domaine restent dans `_built` (état gardé) et sont
  libérées au changement de domaine. Un domaine rouvre sa dernière page vue (`OpenMenu`) ; `OpenTab(menu, page)` cherche par
  `Id` (`Key ?? Title`) puis par titre ; `ShowCommuneTab` cherche les pages de commune dans tous les domaines ; un clic sur une
  commune ouvre Économie → Unités de production si aucune page de commune n'est montrée. Touches dans `Main._UnhandledInput`
  → `MainMenu.HandleShortcut` (Tab et Maj+Tab : page suivante ou précédente du domaine ouvert). Aucune page supprimée :
  Politique = La Promesse, Code civil, Éditeur de lois, Légitimité, Gestion et Création d'entité politique, Organisme, puis
  Légitimité de la commune (`CommuneLegitimacyPage`, clé distincte) ; Société = Besoins, Groupes et attentes, Évolution,
  Comparatif des communes, puis Habitants ; Économie = Budget, Impôts, Stocks, puis Unités de production, Construire,
  Transport, Chaîne de production, Statistiques ; Savoir = L'Athanor, Projets de recherche, Le chantier du Grand Œuvre ;
  Aide = Commandes (`HelpText`, touches et chemins), Glossaire. Plus de menu Carte : `MapModeBar` a un bouton « Calques ▾ »
  (touche M, `Hud.ToggleMapLayers`) qui montre la `MapPage` (filtres, légende) sous la barre, et un bouton qui recadre sur la
  capitale ; `FitWidth` borne sa largeur à celle de la carte ; les lignes de la légende passent à la ligne. Textes « Communes
  → … », « Lois → … », « Population → … », « Recherche → … » remplacés par les nouveaux chemins. Essais : `-- --menu Économie
  --onglet Transport`, `--calques`. Vérifié : 565 tests, démarrage sans erreur, captures 1600 × 900, simulation inchangée.
- Retour à la page précédente (21 décembre 2026) : `MainMenu` garde les pages vues (`Visit(Menu, Page, CommuneId)`, liste
  `_history`, 30 au plus, proposition) ; `Remember` note la page d'avant quand on change de page (pas quand seule la commune
  change : la commune de la visite suit les flèches ◀ ▶ dans `Refresh`). `GoBack` : bouton « ◀ Retour » à gauche du titre
  (grisé sans page d'avant, bulle qui dit où il mène), touche Retour arrière et bouton « précédent » de la souris
  (`Main._UnhandledInput`) ; menu fermé, rouvre la dernière page vue. Revenir dans un autre domaine reconstruit la page
  (son état d'avant est perdu, comme à l'ouverture d'un domaine). Essai : `-- --retour`.
- Mode de carte lié au domaine (21 décembre 2026, fin de la lecture de la nation) : `Map/DomainMapMode.cs`, sans Godot (testé par
  `DomainMapModeTests`), garde le mode affiché, le mode d'avant et le choix à la main. `DomainMapMode.Links` : Politique →
  Légitimité, Société → Besoins, Économie → Propriétaire (noms des modes de `MapModes.All`) ; les autres domaines rendent le mode
  d'avant. `MainMenu.DomainChanged` (titre, ou null à la fermeture, envoyé après `SetWide`, donc avec la carte déjà montrée ou
  cachée) → `Hud` → `DomainMapMode.DomainChanged(domaine, Map.Visible)` → `MapModeBar.Show`. Un clic sur un mode (ou `--mode`)
  passe par `MapModeBar.ChosenByHand` → `ChooseByHand` : ce mode l'emporte jusqu'au retour à « Monde ». Carte cachée (Schéma
  de la nation) : rien ne change. Au démarrage, `Hud` signale en erreur un lien vers un domaine ou un mode qui n'existe pas.
  Essai : `-- --carte origine --menu Société`.
- Mode Légitimité en trois vues (22 décembre 2026) : `Map/LegitimacyMap.cs`, sans Godot (testé par `LegitimacyMapTests`) : noms,
  bulles, production par mois. `MapCanvas.LegitimacyView` garde la vue choisie pour la partie ; `LegitimacyValues` donne la couleur et
  le texte (`MapModeLayer.CommuneValues` porte maintenant une couleur, plus une part). Pôle principal : `CommuneComparison.MainPoles`,
  partagé avec le comparatif. Une commune sans habitant n'a pas de chiffre d'adhésion. `MapModeBar.OpenViews` : `PopupMenu` à choix
  unique. Essais : `-- --mode Production` (ou Adhésion, « Pôle principal »), `--vues` (liste ouverte), `--capitale` (carte centrée).
- Erreurs d'affichage corrigées le 22 décembre 2026 (étape 4 de l'analyse des interfaces, inventaire des données sur la carte
  « origine » au 1er mai 1900, captures 1600 × 900) ; rien de la partie n'y change (simulation 3 ans : 98 130 / 116 698 /
  118 891, 5 319). **Transport** : la liste des conditions d'un accord (`TransportPage.Accords.cs`) montrait le BBCode de
  `LegitimacyText.PoleCode` (une `OptionButton` ne l'interprète pas) : texte simple « LI au prix du marché » avec l'insigne du
  pôle en icône (`AddIconItem`) ; ce texte élargissait la page au-delà du panneau, qui coupait la barre du haut et celle des
  modes. Le formulaire est un `HFlowContainer` (passe à la ligne), les lignes d'accord et les réponses vont à la ligne
  (`AutowrapMode`). **Schéma de la nation** (cercle, `PoliticalBoardCanvas.Circle.cs`) : sur les côtés, un nom prend la place
  jusqu'au bord (120 à 260 px au lieu de 170) et passe sur deux lignes au besoin (`WrapLabel`, coupure à l'espace qui
  équilibre les lignes). En haut et en bas, un nom qui touche un nom déjà posé s'écarte d'un cran de plus (quatre au plus, trait jusqu'à sa pastille) : « Loi d'extension » et « Quotas d'extraction » se chevauchaient. **Chaîne de production** (`ChainDiagram`) : chaque colonne a sa largeur
  (`ColumnWidths` : 170 px au moins, sinon le plus long titre ou la plus longue ligne « produit · n par jour ») ; avant,
  215 px pour toutes. **Stocks** : colonne « Répartition » à 240 px (« Première commune seule » entier) ; la retirer reste à
  décider. **Légitimité** : `LegitimacyText.Amount` (une décimale, « 0 » plutôt que « −0,0 ») dans la barre du haut
  (`TopBar`, avant arrondie à l'unité), Politique → Légitimité, Gestion des entités (`StructurePage`) et le Schéma
  (`PoliticalBoardText`) ; la barre tient toujours en 1 600 px (nom de la caisse coupé par `FitCommuneName` s'il le faut).
  `LegitimacyText.Signed` écrit « < 0,1 » (ou « < 0,01 » en N2) un montant non nul que le format arrondirait à zéro.
  **Impôts** (`RevenuePage`) : « Recettes et dépenses » montre, pour l'État, les entrées puis les sorties par motif du relevé
  du trésor (`GameView.TreasuryFlows`, 30 jours, noms `TrendText.FlowName`) et le solde ; pour une commune, une phrase dit
  que le relevé ne suit que le trésor de l'État ; la fiche n'est remise que si elle change. **Notifications** :
  `Hud.RefreshStatus` les cache tant que la carte l'est (domaine en plein écran, le Schéma) ; elles vieillissent cachées
  (durée inchangée, encore à décider) et restent au journal.
- Données affichées **codées le 22 décembre 2026** (choix « Données affichées, Économie » et « Société » du Socle, étape 4
  de l'analyse des interfaces) ; lecture seule, rien de `Demos.Domain` ni de la partie ne change (simulation 3 ans :
  98 130 / 116 698 / 118 891, 5 319 ; 609 tests). **Budget** (`BudgetPage.Month`) : « Recettes et dépenses du mois » par
  motif tirées du relevé du trésor (30 derniers jours, `GameView.TreasuryFlows`), solde du mois, puis « au rythme actuel, le
  trésor monte » ou « serait vide le … » (`GameView.TreasuryOutlook`, `TreasuryOutlookView` : `DailyNet`, `EmptyOn`, rien
  au-delà d'un siècle). **Doublons** : le trésor n'est plus que dans la barre du haut et Budget, la légitimité dans la barre
  et Légitimité ; retirés d'Impôts (la section devient « Ce que rapportent les impôts » : impôt d'État et TVA du relevé ; la
  caisse d'une commune y reste), de Stocks et de la fiche de l'État (`StructurePage`, phrase qui renvoie à Budget et
  Légitimité) ; Création d'entité ne montre « disponible » que pour le pôle qui paie (`FillPoles(…, payer)`).
  **Stocks** : colonnes Total, Consommé par jour (moyenne 30 jours, `ProductionHistory.DailyUse`), Jours de réserve
  (`ProductionHistory.ReserveDays` : stock divisé par la consommation moins la production par jour,
  `DailyProduction`, moyennes sur 30 jours, décidé le même jour ; en rouge sous 30 jours, `StocksPage.ReserveWarningDays`,
  proposition ; « monte » ou « stock stable » sans rouge quand la production couvre la consommation, `ReserveText`) ; répartition État · communes · privé et SCOP dans la bulle de la ligne. **Taux** (`RateText`) :
  ce qu'un taux rapporte par mois (« ≈ 9 % de la richesse par mois », « +2,1 de légitimité par mois », 30 jours), taux par
  jour dans la bulle : Impôts, Légitimité (colonne « Gain/mois »), Légitimité de la commune, fiche de l'État et salaires
  de la préfecture. **Chômage** dans la barre du haut après les habitants (`GameView.UnemploymentRate`, tendance 30 jours
  `TrendHistory.UnemploymentChange`, stable sous un demi-point, proposition d'affichage ; rouge et flèche montante rouge,
  `UiTheme.ShowTrend(…, upIsBad)`) ; alerte `AlertKind.Unemployment` pour une commune au-dessus de
  `ClassTransitions.UnemploymentThreshold` ; Habitants écrit les chômeurs en rouge au-dessus. **Besoins** : chaque case
  donne la moyenne du mois en cours, plus bas du mois dans la bulle (`NeedMonthLedger`, relevé chaque jour par
  `Simulation.NeedsThisMonth` avec la mesure de l'Athanor `NeedCoverage`, pondéré par les membres, repart au 1er du mois ;
  `GameView.NeedsThisMonth`) ; alerte `AlertKind.NeedDip` d'un besoin sous 80 % en moyenne du mois
  (`SocietyAlerts.NeedDipThreshold`, proposition ; Se nourrir écarté si la faim est déjà signalée) ; l'Athanor dit quel
  besoin est sous 90 % ce mois-ci (`GameView.ExileNeedsThisMonth`, `Simulation.ExileNeeds`). **Noms** : Comparatif
  « Légitimité surtout » (colonne Commune à 140 px pour que tout tienne en 1 600 px), Habitants « Part des habitants par
  pôle », Groupes et attentes : nom court sur chaque bulle (`PopulationText.ShortGroupName`, coupé par `GroupMap.Fit`,
  dessous si la place manque au-dessus), nom complet dans la bulle de survol. Tests `DisplayedDataTests`,
  `SocietyAlertsTests` (`SocietyAlerts.cs` compilé dans les tests).
- Messages et pages vides **codés le 22 décembre 2026** (Socle, « Données affichées, messages et pages vides » ; derniers choix
  de l'inventaire des données) ; rien de `Demos.Domain` ni de la partie ne change (simulation 3 ans : 98 130 / 116 698 /
  118 891, 5 319 ; 613 tests). **Bilan du mois** : catégorie à part `MessageCategory.MonthReview` (« Bilan du mois »,
  `Main.ReviewPeriods`), en « Journal seulement » par défaut dans `MessageSettings` ; `Reviews` devient « Saison et bilan de
  l'année », toujours en notification ; le joueur remet le bilan du mois en notification dans Journal → Réglage des messages
  (la page liste les catégories de l'énumération). Pause du 1er janvier et durée des notifications (7 s, quatre au plus)
  inchangées. **Pages grisées** (`MainMenu`) : `Page.Greyed` donne la raison au survol, null quand la page a un contenu ;
  `PageAvailability` (sans Godot, compilé dans les tests) : `ComingSoon` (Projets de recherche, par `Coming(...)` :
  « À venir. » et ce que la page contiendra), `Promise` (grisée sans Promesse : « Sans exil : cette partie n'a pas de
  Promesse. », `GameView.HasPromise`, vrai aussi pour un pacte déchiré), `GreatWork` (grisé avant l'acte III, qui commence au
  choix de l'Œuvre, `GameView.CurrentAct`). `MainMenu.UpdateGreyed` relit l'état à chaque image (domaine ouvert) : bouton
  `Disabled`, raison en `TooltipText`. Une page grisée ne s'affiche jamais : `ShowPage` passe à la suivante qui s'ouvre
  (`OpenPage`, dans le sens de Tab ou Maj+Tab ; Politique s'ouvre donc sur le Code civil en bac à sable), `Refresh` quitte une
  page devenue grisée (continuer sans promesse) ; `OpenTab` (liens, alertes, notifications, `--onglet`) vers une page grisée
  donne une notification « page : raison » et garde la page du domaine déjà ouvert, sinon ouvre la suivante. Le lien « La
  Promesse » du bilan de l'année était déjà caché sans jauge. Tests `MessagesAndEmptyPagesTests`.
- Forme des menus **codée le 22 décembre 2026** (Socle, « Forme des menus » ; étape 5 de l'analyse des interfaces) ; rien
  de `Demos.Domain` ni de la partie ne change (simulation 3 ans : 98 130 / 116 698 / 118 891, 5 319 ; 613 tests).
  **Colonne** (`MainMenu`) : dans un domaine qui a des pages de la commune, légende « Toute la nation » au-dessus des pages
  de la nation, puis « Une commune » au-dessus de celles d'une commune (28 décembre 2026 ; avant, la liste des communes,
  `FocusMenu`, qui se lisait comme une page « Première commune » et doublait la pastille ; elle n'est plus que dans
  `PlacePill`, test `MenuColumnTests`, et `--verifier-pages` signale une liste dans la colonne) ; pages renommées `MainMenu.NationLegitimacyPage` (« Légitimité de la nation ») et `CommuneLegitimacyPage`
  (« Légitimité de la commune »), les liens passent par ces constantes. Icônes : `IconRegistry.MenuPaths` reçoit le Schéma
  (menu-carte.svg) et le Journal (obj-administration.svg) ; une page sans icône prend celle de son domaine
  (`DomainIcon(title, 16)`). **Largeur** : `PanelWidth` 900 et `WidePanelWidth` 990 (proposition), réduites par
  `PanelWidthFor` pour garder `MapMinWidth` 320 px de carte ; `Page.Wide` (Code civil, Unités de production, Construire,
  Comparatif des communes, dont la colonne Commune passe à 200 px) remplace `Menu.Wide` ; `SetWidth` à chaque page ; la
  page est dans un `ScrollContainer` (`_pageScroll`) et n'élargit plus le panneau. Essai `--verifier-pages` (avec une
  fenêtre) : `MainMenu.CheckPageWidths` ouvre chaque page et écrit « ERROR: page plus large que le panneau » si elle
  dépasse. Corrigés pour tenir : menus des axes de Groupes (`ClipText`), légende des relations en `HFlowContainer`
  (`UiTheme.RelationLegend`), intro du Journal, `LineChart` (bornes du libellé). **Lieu** (`PlacePill.cs`) : pastille à
  droite de l'en-tête, avant « Fermer », même capsule de 300 × 40 px (proposition) dans tous les modes, listes plates
  à l'intérieur, en mode Nation (libellé), Commune (◀ liste ▶) ou Choice (liste d'une page qui
  implémente `IPlacePage` : `Places`, `PlaceId`, `ChoosePlace`, avec `PlaceOption`) ; la barre de commune sous l'en-tête
  est supprimée. `IPlacePage` : Besoins, Groupes, Évolution (par `CommuneChoice`, modèle sans bouton), Code civil
  (`StructurePicker.EntityPlaces`, ligne « Entité » cachée), Impôts (`RevenuePage`), Schéma de la nation ; `Page.Nation`
  (Légitimité de la nation, Comparatif, Budget, Stocks) montre « Toute la nation ». La liste « Commune » de l'aide dans
  Budget reste : c'est un champ du formulaire. L'en-tête a 42 px de haut pour que le corps ne bouge pas. **Titres**
  (`UiTheme`, `SheetText`) : titre de la page dans l'en-tête seulement (grands titres retirés du corps : Construire,
  Athanor, Grand Œuvre…) ; parties en petites majuscules grises (`SectionSize`, `SheetText.Part`/`Section`, bulle sur une
  marque « (?) », `HintMark`) ; nom d'un élément en gras (`UiTheme.ElementName`, `BoldFont`, `SheetText.Heading`,
  `ElementSize`) sans majuscules forcées ; `HintText.MetaUnderlined = false` (pointillés sur les seuls `[hint]`).
  `SheetText.Rows` met les lignes « libellé : valeur » en tableau BBCode : fiche d'un bâtiment (`BuildingsPage._info`,
  un `HintText`), Aide → Commandes (`MainMenu.HelpText`, `TextPage` en `RichTextLabel`). « Brouillon » quitte les boutons
  et les titres (« Amender », « Abroger », « Préparer la loi », « En préparation (n) ») ; les messages de `PlayerDesk` et
  les bulles le gardent. Reste : l'avertissement CS8602 de `src/Demos.Domain/Map/Roads.cs` (domaine, non touché) ; avec
  une page large, la barre des modes de la carte passe sur trois lignes.
- Pages en plein écran (22 décembre 2026, choix de l'utilisateur : peu lisibles dans le panneau) : `Page.Full` remplace `Menu.Full` et
  `Page.Wide` (et `WidePanelWidth`, 990 px). En plein écran : le Schéma, Éditeur de lois, Groupes et attentes, Unités de production et
  Chaîne de production (demandées), Code civil, Construire et Comparatif des communes (anciennes pages larges) ; les autres
  gardent `PanelWidth` 900. `SetWidth(open, full)` cache la carte, donc la barre des modes et le panneau Alertes / Suivi (ses
  enfants). Notifications en plein écran, Schéma compris (décidé le 22 décembre 2026) : seules celles de poids `EventWeight.Important` se
  montrent, par-dessus la page (`NotificationStack.ImportantOnly`, posé par `Hud.RefreshStatus`) ; les autres vieillissent
  cachées ; au-delà de quatre, une cachée part avant une visible. Essai : `--essai-notifications`. À l'ouverture d'un domaine, la carte reste montrée jusqu'à `ShowPage`
  (sauf pour le Schéma) : le mode lié au domaine s'applique même si sa première page est en plein écran. Le centrage sur la commune
  (`_centerOn`) attend que la carte soit de nouveau visible. `ChainDiagram.AvailableWidth` écarte les colonnes de 74 à 200 px
  (proposition) pour remplir la largeur. `--verifier-pages` contrôle aussi le plein écran. 613 tests.
- Couleur par rang social (22 décembre 2026, choix de l'utilisateur parmi trois dessins) : `UiTheme.RankColor` (ouvriers #45d0e0, professions
  intermédiaires #f28cc8, cadres #f2ead6), hors des teintes des pôles ; avant, les rangs prenaient `SeriesColor`, dont le bleu et le vert
  sont ceux de SE et EC. `GroupMap` : bulle à la couleur du rang, pastille au bord pour le pôle du troisième axe, anneau détaché
  autour du groupe choisi, nombre dans la bulle (à sa droite sous 22 px de rayon), nom sur la largeur du quart quand le groupe est
  seul sur sa ligne. `PopulationText.RankMark` (carré et nom, BBCode) : légende et fiche de Groupes et attentes, Habitants. Barre et courbes par rang
  (Habitants, Évolution) et en-têtes de Besoins dans les mêmes couleurs. 618 tests.
- Cadres des schémas de production (22 décembre 2026, demande de l'utilisateur ; remplace les cadres bleu, violet et orange décrits plus haut
  et plus bas) : la couleur ne dit que le propriétaire. `UiTheme.DrawRelationFrame` : cadre gris clair, en pointillés (autre commune)
  ou plein (autre préfecture) ; `UiTheme.DrawShortageMark` : triangle « ! » au coin de la boîte quand des matières ont manqué ;
  `UiTheme.LegendMark` : entrée de légende dessinée. `ChainDiagram`, `FlowDiagram`, `RelationLegend` ; `RelationColor` et
  `OtherPrefecture` retirés, `FlowText.Line` écrit le lieu sans couleur.
- Choix d'un emplacement et terres altérées (28 décembre 2026) : « Choisir l'emplacement » (et le déplacement) d'un bâtiment d'extraction ou
  d'une ferme coche le filtre « Ressources minières et sols », rendu à son état d'avant à la pose ou à l'annulation, sauf si le joueur y
  touche. Ce filtre montre aussi les carrés de forêt et de terre fertile usés (orange, rouge à 60 %) ou en régénération (contour vert), état au
  survol (`Map/Layers/LandWearLayer.cs`, `GameView.AlteredLands`, `UiTheme.LandWearColor`). Il ne montre pas les terres fertiles ni les forêts
  elles-mêmes (décidé : pas pour le moment). Bandeau de la pose (« Impossible ici : … ») sous la barre des modes, à côté du suivi, sur
  plusieurs lignes s'il le faut (`OverlayLayout.Banner`). Essai `--verifier-emplacement <dossier>`.
- Dessins des bâtiments (28 décembre 2026, dessins de l'utilisateur) : `BuildingBackdrop`, sous la fiche de droite d'Unités de production (superposés
  dans un `MarginContainer` ; il ne défile pas), toute la largeur, calé en bas. Image `game/assets/batiments/<type>.webp`, nommée d'après
  l'identifiant de `buildings.json` (originaux dans `dessins/`, à côté du dépôt) ; un type sans image garde le fond uni ; les 55 types en ont une, celle de l'Athanor, en hauteur, centrée à la hauteur des autres. Le shader
  `shaders/interface/dessin.gdshader` inverse le crayon : papier transparent, traits clairs, fondu vers le haut ; réglages dans
  `UiTheme.DrawingMaterial` (force 0,35, fondu sur 45 % du dessin : propositions). Test `BuildingDrawingTests` (chaque nom est un type). 789 tests.
  **Plan d'un domaine** (même jour) : `MenuBackdrop`, derrière le corps du panneau (`MainMenu`, choisi dans `ShowPage`), feuille entière à droite,
  même shader sans fondu, `UiTheme.MenuDrawingMaterial` (force 0,2 : proposition) ; image `game/assets/menus/economie.jpg`. Huit pages d'Économie ;
  pas Unités de production, qui a déjà le dessin du bâtiment (choix de l'utilisateur). Société : `societe.webp`, sur ses cinq pages.
  Les graphiques d'Évolution et de Statistiques n'ont plus de fond (`LineChart.Transparent`), pour laisser voir le dessin ; celui de Légitimité garde le sien.
  La légende d'un graphique passe à la ligne quand un nom ne tient pas (`LineChart`) ; les courbes commencent alors plus bas.
  Politique : `politique.webp`, une charte écrite, à 0,1 (`UiTheme.WritingStrength`, proposition) pour ne pas se mêler au texte des pages. Savoir : un dessin par page
  (`MainMenu.PageDrawings`) : L'Athanor reprend celui du bâtiment, Projets de recherche (page encore grisée) a `projets-de-recherche.webp`, en largeur,
  donc calé en bas ; le chantier du Grand Œuvre garde le fond uni. Un domaine, son image et sa force : une ligne dans `MainMenu.MenuDrawings`.
- Menu Population (refait le 21 novembre 2026), en lecture, pour toute la nation ou une commune : « Besoins »
  (`PopulationNeedsPage` : tableau en couleurs besoin × rang, clic → causes du manque en barre, groupes, croissance et
  pôles poussés), « Groupes et attentes » (`PopulationGroupsPage` : carte `GroupMap`, une bulle par classe sur deux axes
  au choix, le troisième en couleur ; fiche : pôles voulus, adhésion, lois rejetées et acceptées, pressions comparées
  aux seuils de `ClassTransitions`, besoins, puis commune par commune), « Évolution » (`PopulationHistoryPage` : courbes
  de la satisfaction de chaque besoin, des membres par rang, de l'adhésion par pôle, du chômage par rang, de la richesse).
  Relevés sans effet sur la partie : `SocialClass.NeedDetails` (`NeedRecord`, par `Consumption`) et `LawStances`
  (`LawStance`, par `LawEffects`), lus par `SocialClassView.NeedDetails` / `LawStances` (`LawStanceView`).
  L'ancienne vue d'ensemble est devenue Communes → Habitants (`PopulationOverviewPage(view, Focus)`).
- Légitimité (23 novembre 2026) : Population → « Légitimité » (`LegitimacyPage` : par pôle stock, gain/jour, gagné,
  dépensé et solde sur 30 jours ; gain par loi et par pôle ; dépenses récentes ; courbe du stock, `LegitimacyHistory`
  relevé par `Main` chaque jour, un point par jour sur 30 jours puis un par mois) et Communes → « Légitimité »
  (`CommuneLegitimacyPage` : produit de la commune et sa part du pays, par pôle, par groupe, par loi avec
  `GameView.LawEfficiencyIn`). Relevé sans effet sur la partie : `LegitimacyLedger` (dans `LegitimacyPool.Ledger`,
  30 jours) note les gains (`LegitimacyPool.Earn`, appelé par `LawEffects`, jour ouvert par `Simulation` avec
  `BeginDay`) et les dépenses avec leur motif (`LegitimacySpendingKind`, paramètre des `TrySpend`/`TrySpendOnCredit`,
  et `Add` pour un vote annulé) ; lu par `GameView.LegitimacyLedger()` (`GameView.Legitimacy.cs`). Textes et bulles
  dans `LegitimacyText.cs`. `LineChart` descend sous 0 quand une valeur est négative (pôle en dette).
- Budget de l'État (25 novembre 2026) : menu Économie (ancien Ressources) → « Budget » (`BudgetPage`, textes `BudgetText.cs`),
  « Impôts » (`RevenuePage`, ancien Revenus), « Stocks ». Domaine `src/Demos.Domain/Economy/Budget.cs` : `BudgetItem`
  (Dotations CO, votées par habitant et par an, `BudgetItems.IsPerResident` ; Chantiers PO, Routes PO, Investissements CO), `BudgetPlan`, `StateBudget` (`World.Budget` : en vigueur,
  dépensé de l'année, brouillon, voté en attente) et `BudgetEnvelope` (`World.EnvelopeOf(item)`, un `Treasury` plafonné :
  `Treasury` n'est plus scellé, ses membres sont virtuels). Chantiers, camp de base et siège de préfecture paient par
  l'enveloppe Chantiers, fondation et rachat par Investissements, routes de l'État par Routes (`World.FundOf`). Vote,
  annulation, 1er du mois et dotations dans `Simulation.Budget.cs` (dotations versées par `PayGrantsIfDue` le 1er
  jour joué de chaque mois : un douzième du montant par habitant × les habitants de chaque commune) ; lecture `GameView.Budget()` (`GameView.Budget.cs`) ; actions
  `PlayerDesk.Budget.cs`. Fin du relais : `WorkDay.PayInMoney` et `Supply.PayerOf` font payer un bâtiment public
  d'une commune par sa caisse seule (hors commune, une préfecture : le trésor). Réglages `Budget*` (feuille Constantes).
  Chiffres agrégés dans `PopulationStats.cs` (`NeedCells`, `UnemployedByRank`, `AdhesionByPole`, `NeedsByRank`), bulles d'aide (règles et constantes du
  moteur) dans `PopulationText.cs`. Graphiques dessinés par Godot, réutilisables : `LineChart` (courbes, axe serré
  autour des relevés sauf pour une part, survol) et `StackedBar` (barre en parts) ; couleurs `UiTheme.SeriesColor`.
  La simulation ne garde pas d'historique : le relevé (`PopulationHistory`, `MainMenu.History`) est pris par `Main`
  chaque jour joué, tassé à un relevé par mois au-delà d'un an (décidé le 21 novembre 2026 ; de même pour `ProductionHistory`, dont `MonthStarts` sert au tableau de Statistiques et à `FlowText`), et ne dure que la partie. `SocialClassView` porte aussi les pôles, le nom de l'idéologie, les chômeurs, les revenus
  et manques de la saison, la richesse par membre et les lieux de travail (`WorkplaceView`).
- Communes → Statistiques (15 novembre 2026), en lecture (`ProductionStatsPage`) : pour la commune du menu (avant le
  20 novembre : toutes les communes ou une
  seule, courbe mois par mois du produit choisi (production, utilisé, envoyé, perdu en route, perdu au stockage, stock
  en fin de mois) et tableau de tous les produits pour le dernier mois fini. Compteurs sans effet sur la partie :
  `Market.TallyOf` (utilisé = `TryBuy` + `TryWithdraw`, envoyé = `Take`, perdu au stockage = `Keep`, perdu en route =
  `CountLostInTransit`, appelé par `Trade` et `SupplyLines` dans la commune de départ, 20 novembre 2026 ; les stocks
  hors entrepôt — réserves des lignes, combustible, réserve de chantier, produits des habitants, `World.StocksOutsideStorage` —
  se périment en fin de journée par `Storage.SpoilOutsideStorage`, comptés par `Market.CountLost`) et
  `World.CountProduced` (appelé par
  `Simulation.CountProduction` après la journée de travail) ; lecture par `GameView.ProductFlows` (totaux depuis le
  début). Relevé quotidien par l'interface (`ProductionHistory`, `MainMenu.ProductionHistory`), pris avec celui de la
  population ; un mois = différence entre deux relevés.
- Communes → Chaîne de production (15 novembre 2026, `ProductionChainPage`) : schéma d'une commune (`ChainDiagram`,
  dessiné par Godot, en bandes depuis le 19 novembre 2026 : une bande par besoin nourri — Se nourrir, Se distraire,
  S'habiller, Se meubler, puis Chantiers, Énergie, Services, Autres —, un bâtiment dans la première qu'il nourrit, sans
  doublon ; dans chaque bande, colonnes selon la profondeur, ce qui va droit au besoin dans la dernière ; produit
  écrit sur les flèches ; bande « Sans recette » en bas, lue par `GameView.BuildingsWithoutRecipe` ; cadre orange
  quand les matières ont manqué, « Suivre » un produit estompe le reste) ;
  en lecture seule depuis le 19 novembre 2026 : un clic sur un bâtiment ouvre Unités de production sur lui
  (`MainMenu.ShowBuilding` → `BuildingsPage.Show`) ; cadre extérieur bleu ou violet pour un bâtiment relié par une ligne
  à une autre commune. Lecture : `GameView.ProductionChain(communeId)`. La part que les
  matières ont permise est retenue par `WorkDay.Run(…, supplyShares)` dans `World.SupplyShares` (sans effet sur la
  partie).
- Lignes d'approvisionnement (règle décidée le 15 novembre 2026, dans le document des règles, Économie →
  Approvisionnement) : `SupplyLines` (domaine) — `ProblemWith` (deux bâtiments publics, le client utilise le produit,
  pas de doublon), `RunDaily` (dans la même commune après chaque étape de la chaîne, servi le jour même ; entre
  communes après la journée de travail, servi le lendemain : `Simulation.SplitSupplyLines`, 20 novembre 2026 ; part de la production du jour, 50 % par défaut, plafonnée
  au besoin du client pour un jour moins sa réserve ; payée au prix du marché entre communes, gratuite dans la même ;
  perte de transport et trafic de routes entre communes ; lignes dans l'ordre de la liste, la plus ancienne d'abord sauf
  priorité changée par `World.MoveSupplyLine`). La réserve du client
  (`World.ReserveOf`) passe en premier dans `Supply.Acquire`. `Market.TryDeliver` cède les produits d'un vendeur.
  Actions : `Simulation.TryAddSupplyLine` / `RemoveSupplyLine` / `SetSupplyLineShare` (5 % à 100 %), par
  `PlayerDesk.Supply.cs`. Lecture : `GameView.SupplyLines`, `SupplierCandidates`. Interface : Unités de production
  (`SupplyLinesPanel`), flèches blanches épaisses sur le schéma. Ligne bloquée faute de bâtiment logistique (20 novembre
  2026, maquette 2) : `SupplyLineView.MissingLogistics` / `SupplierCandidateView.MissingLogistics` (`GameView.CanTrade`) ;
  avertissement orange au-dessus des lignes, mention « ne livre pas : aucun bâtiment logistique » et bulle sur la ligne,
  « sans bâtiment logistique » dans le menu des fournisseurs. Sans ligne, rien ne change
  (référence 3 ans : 251 177).
- Noms des bâtiments (décidé le 19 novembre 2026) : calculés, jamais écrits à la main. `World.DisplayNameOf` : type,
  puis le produit de la recette en cours entre parenthèses (« Atelier (Farine) ») ; sans produit, le type seul ;
  doublon dans la même commune : numéro à partir du deuxième (« Atelier (Farine) 2 »). Communes, préfectures et
  organismes gardent leur nom. `GameView.NameOf` et le schéma Structure l'utilisent, `PlayerDesk` aussi ; plus de
  `name` pour les bâtiments dans `partie-depart.json`. Le carré du propriétaire : `SheetText.OwnerSquare` /
  `SheetText.Structure` dans les fiches (BBCode), icônes dans les arbres et menus, rien dans la barre de messages.
- Flux d'un bâtiment (19 novembre 2026) : `GameView.BuildingFlows` — sources (ses lignes, puis les producteurs de ses
  matières dans la commune, ou « aucun producteur ») et destinations (ses lignes, les bâtiments de la commune qui
  utilisent son produit, les habitants pour un besoin, les autres communes par les échanges), chacune avec
  `PlaceRelation` (même commune, autre commune de la même préfecture, autre préfecture : `GameView.RelationBetween`).
  Textes partagés dans `FlowText.cs` (la quantité envoyée aux autres communes vient du relevé mensuel). Structure →
  fiche d'un bâtiment : sections « D'où viennent ses matières » et « Où part sa production ». Unités de production :
  petit schéma `FlowDiagram` (sources | bâtiment | destinations, cadre bleu ou violet hors de la commune, clic sur un
  autre bâtiment pour le choisir), puis recette, lignes d'approvisionnement (`SupplyLinesPanel`), postes, chauffage,
  vente, nationalisation. Couleurs : `UiTheme.RelationColor`, légende `UiTheme.RelationLegend`. Étape B
  (réglages d'achat et de vente) : voir le point suivant.
- Réglages d'achat et de vente des bâtiments publics (étape B, décidée le 19 novembre 2026, dans le document des
  règles, Économie) : `SupplySettings` (domaine) — `OnlyFromLines`, `RefusePrivate`, `RefuseCooperative`,
  `ReserveDays` (0 à 30), `NoExport` ; `PurchaseRulesFor` donne à `Supply.Acquire` (par `WorkDay`) les `PurchaseRules`
  (marché permis, vendeurs permis) ; `ApplySales` met chaque jour au marché la réserve de l'État (`Market.SetHeld` :
  ni achats ni échanges, mais l'État et ses lignes si) et le refus d'envoi (`Market.SetNotExported`), par commune et
  produit. Acheteurs : `Market.QuantityForSale` / `TryBuy(…, allowed)` ; sans réglage, chemin identique à avant
  (référence 3 ans : 251 177). Brique de loi `choix-fournisseurs` (« Choix des fournisseurs publics », Permission
  autorisée par défaut, sujet = la sorte de vendeur) → `AppliedLaws.MayRefusePrivate` / `MayRefuseCooperative`.
  Priorité des lignes : `World.MoveSupplyLine`. Actions : `Simulation.SetSupplySettings`, `MoveSupplyLine`, par
  `PlayerDesk.Supply.cs`. Interface : `PurchaseSalePanel` et ↑ ↓ dans `SupplyLinesPanel` (Unités de production) ;
  fournisseur écarté barré dans `FlowDiagram` (`FlowEndView.Blocked`). Lecture : `GameView.SupplySettingsOf`.
- Menu Communes (20 novembre 2026, ex-menu Production) : ses onglets (Unités de production, Construire, Transport,
  Chaîne de production, Statistiques, Habitants, Légitimité) montrent tous la commune choisie, affichée au-dessus d'eux avec ◀ ▶ pour passer
  à une autre (`CommuneFocus`, `MainMenu.Focus`, gardée d'un onglet à l'autre et quand le menu se ferme). Plus de menu
  déroulant de commune dans ces pages : Unités de production cache le menu « Entité » (`StructurePicker.FixEntity`),
  Transport ne montre que les liaisons de la commune, Statistiques n'a plus « Toutes les communes ». Un clic sur une
  commune de la carte ouvre ce menu sur elle (`MainMenu.ShowClicked` ; une préfecture ouvre toujours sa fiche dans
  Structure) ; la carte se centre sur la commune à chaque changement et à l'ouverture du menu
  (`MapCanvas.CenterOnCommune`, à l'image suivante pour tenir compte de l'élargissement du menu).
- Barre du haut, partie centrale **codée le 26 décembre 2026** (analyse des interfaces, étape 6, proposition 1) ; remplace le
  trésor et la caisse côte à côte du 8 décembre ; rien de `Demos.Domain` ne change (628 tests). **Lieu** : `BarPlace` (sans
  Godot, testé), toute la nation au départ, ou la commune du `CommuneFocus` ; `CommuneFocus.Chosen` (levé même si c'était déjà
  elle, pas quand `Current` prend la première par défaut) ramène la barre sur la commune choisie dans les menus ou sur la
  carte ; choisir la nation ne change ni la commune des menus ni la carte. Bouton de la nation (aller et retour à la même
  commune), ◀ ▶, et `PlacePopup` (`BarPopups.cs`) : lieu, habitants, indicateur choisi, trésor ou caisse. **Chiffres**
  (`BarFigure` : nom au-dessus, chiffre et flèche dessous, largeurs fixes, proposition) : trésor ou caisse → Budget (le trésor
  est aussi dans la bulle de la caisse) ; habitants → page Habitants de la commune, ou Évolution pour la nation ; indicateur
  → Comparatif des communes trié, le pire en tête (`MainMenu.ShowComparison`) ; son nom ouvre `IndicatorPopup`. Les cinq
  (`BarIndicator`, `PlaceFigures`, `IndicatorText`) sont les chiffres du comparatif ; rouge : chômage au-dessus du seuil de la
  règle, besoins sous 80 %, logements manquants, stockage plein (proposition). Le choix dure la partie. `TrendHistory` garde un
  `PlaceFigures` de la nation et de chaque commune. `ResourcesPopup` suit le lieu (`GameView.NationResources`, la somme).
  **Alerte** `AlertKind.EmptyTreasury` à zéro ou en dessous. Essais : `--lieu <commune|nation>`, `--volet
  <lieux|indicateur|ressources>`, `--verifier-barre` (avec une fenêtre : vrais clics sur chaque case, « ERROR » sinon ;
  `TopBar.Check.cs`), `--legitimite <montant>` (chaque pôle à ce montant). Tient en 1600 px (essayé de −300 à 12 000 par pôle ; corrigé le
  27 décembre 2026, `TopBar.FitLegitimacy`, `LegitimacyFit`) : une décimale, puis sans décimale, puis en milliers (« 1,2 k »), avant que
  le nom du lieu descende sous 124 px (proposition) ; le montant exact reste dans la bulle. Sous 1 500 px environ, elle déborde encore.
  Tests `TopBarTests`, `LegitimacyFitTests`.
- Organismes et préfectures **codés le 27 décembre 2026**, aucune règle changée. **Politique → Organisme** (`OrganizationPage`) :
  un bouton par organisme et « Créer un organisme », puis le formulaire de création ou la fiche (caisse, ventes, direction,
  énergie fournie, bâtiments, réglages, décisions, dissolution confirmée). `SettingsForm` sert aux deux. `OrganizationDraft` (sans
  Godot) : le budget suit la proposition du moteur tant que le joueur n'y touche pas. `PlanOrganization` n'est rappelé que si le
  formulaire, la composition ou le jour change. Alerte « Budget trop bas » sous 90 % du budget proposé (proposition,
  `OrganizationText.LowBudgetShare`). Actions : `PlayerDesk.Organizations.cs`. **Bâtiment confié** (`BuildingSheet.OrganizationId`) :
  « Géré par … » ouvre l'organisme (`MainMenu.ShowOrganization`), postes et combustible grisés avec la raison
  (`BuildingsPage.ApplyManaged`). **Journal** : `Main.NoteOrganization`, catégorie `MessageCategory.Organizations` ; décision
  courante au journal seulement (`JournalEntry.JournalOnly`), `Blocked` et `NoDirection` en notification, une par organisme et
  par jour. **Préfectures** : poste nommé dans `BudgetText`, caisse, habitants, dotation et postes pourvus dans `StructurePage`
  (en rouge : siège vide ou en chantier), « payée par » dans `ConstructionPage` (`GrantPayer`). Essai `--verifier-organisme
  <dossier>` (avec une fenêtre : vrais boutons sur deux mois ou plus par domaine, 26 captures, « ERROR » sinon ; `OrganizationPage.Check.cs`).
  Le relevé de la légitimité garde le nom d'un organisme, pas son identifiant, qui sert au suivant une fois libéré.
  **Domaines** (27 décembre 2026) : liste « Domaine » à la création ; `SettingsForm.Fill` refait objectifs et priorités d'après
  `GameView.ObjectivesFor` et `PrioritiesFor`, `OrganizationDraft.SetDomain` repart de zéro et `Offer` remplace un choix absent du
  domaine. Éducation : `OrganizationText.ClosesPosts` avant de créer, « Élèves formés », places ouvertes
  dans la fiche d'une école (`OpenPlaces`). L'essai vérifie aussi que la page tient dans sa largeur (26 captures).
  **Chauffage** (28 décembre 2026) : deux boutons « Le moins cher » et « Le moins polluant » dans `SettingsForm`, à la création et dans la
  fiche, cachés pour l'énergie (son objectif décide). `OrganizationDraft.Heating` passe par `Settings` et `Of`, et revient à `Cheapest` dans
  `SetDomain`. `ManagedNote` et `LockedReason` sont les mêmes pour tous les domaines : l'organisme choisit le combustible chaque mois, le
  choix à la main reste grisé. Combustible payé au prix du marché : dit au survol du budget (`BudgetHint`), de la caisse et de « Achats et
  ventes » (`PurchaseSalePanel`, dont les choix ne valent que pour les matières). L'essai attend la première décision de l'organisme de
  l'énergie (102 jours au plus) : la mine vend maintenant aux bâtiments publics et garde ses postes jusqu'au 1er avril.
  Tests `OrganizationPageTests`.
- Lois sur l'énergie affichées, **codé le 27 décembre 2026**, aucune règle changée. Textes dans `EnergyLawText` (sans Godot) ;
  `EnergyLawText.Value(définition, valeur)` remplace `SheetText.Value` : position du milieu nommée, eau gratuite en %. **Éditeur de
  lois** : trois boutons pour une brique à trois positions ; partie « Effet sur l'énergie » de la fiche et alerte rouge au-dessus de
  « Voter » quand le manque non couvert par le secours dépasse celui d'aujourd'hui (`Warnings`, `FuelImpact.UncoveredNow`). `EnergyImpactOf` n'est rappelé que
  si le brouillon, les votes ou le jour change (`LawCommissionPage.ImpactOf`). Le moteur compte aussi les lois déjà votées : `Own`
  retire d'une nouvelle loi ce qui ne vient pas d'elle. **Bâtiment** : combustible vraiment utilisé, interdit grisé et refusé par
  `PlayerDesk.SetHeating`, secours de la veille, eau gratuite, logements d'abord. **Organisme** : « Servir d'abord » grisé
  (`SettingsForm.ImposeHousingFirst`). Essai `--verifier-lois-energie <dossier>` (avec une fenêtre, 10 captures ;
  `LawCommissionPage.Check.cs`). Tests `EnergyLawTextTests`.
- Pas branché, volontairement : `SetPrice` (prix fixés par le joueur : question ouverte des prix dynamiques).
  Prompt de la session d'intégration : `prompts/prompt-integration-interface.md`, à côté du dépôt.
