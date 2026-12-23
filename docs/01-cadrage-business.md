# Njord — Cadrage business

| | |
|---|---|
| **Statut** | Version 1, issue de l'atelier de cadrage du 17/12/2026 |
| **Portée** | Besoins, fonctionnalités et priorités. L'architecture logicielle fait l'objet d'un document séparé. |
| **Usage** | Guideline pour l'implémentation : toute fonctionnalité développée doit se rattacher à une exigence de ce document. |

---

## 1. Vision

Njord est une application desktop de salle de marchés **pré-trade**, écrite en C#. Elle couvre tout le cycle d'une stratégie de trading, de l'idée jusqu'à la production :

> ingestion de market data → recherche et analyse → pricing → scripting de stratégies → backtest → optimisation → trading simulé → trading live et passage d'ordres → monitoring et risque.

L'interface est organisée en **plugins spécialisés** (data, analyse, strategy studio, trading, monitoring) que l'utilisateur assemble dans des dashboards et workspaces personnalisables.

### 1.1 Différenciation

Deux axes priment sur tous les autres. En cas d'arbitrage, ils l'emportent.

1. **Continuité de la recherche jusqu'au live.** Une stratégie s'écrit une seule fois. Le même code et les mêmes données servent au backtest, au trading simulé et au live, sans réécriture. L'écart entre le backtest et le live doit être minimal et mesurable.
2. **Ergonomie.** L'expérience est fluide et cohérente, à l'opposé de la lourdeur des outils institutionnels : vues liées, workspaces, réactivité de l'interface même sous forte charge de données.

### 1.2 Trajectoire

- **Court terme** : outil personnel, puis utilisé par une petite équipe, chaque utilisateur sur son propre poste.
- **Long terme** : commercialisation. Les choix d'aujourd'hui ne doivent pas l'empêcher (licences, sécurité, conformité et qualité de produit sont prévus mais différés).

### 1.3 Contexte de réalisation

Le développement est mené en solo, assisté par IA, avec des collaborations ponctuelles. Conséquences :

- un périmètre cible ambitieux, mais une **livraison par jalons courts**, chacun utilisable ;
- un code découpé, documenté et testé, pour qu'un contributeur ponctuel ou un agent IA puisse intervenir sur une partie sans maîtriser l'ensemble ;
- **le moins possible de dépendances externes**.

---

## 2. Utilisateurs

| Profil | Besoins principaux | Plugins clés |
|---|---|---|
| **Trader systématique / low latency** | Faire tourner des stratégies automatisées, superviser leur comportement, intervenir vite en cas d'incident, maîtriser la latence. | Strategy studio, Trading & monitoring |
| **Quant / chercheur** | Explorer des données, prototyper (Python), écrire des stratégies (C#), backtester, optimiser, valider statistiquement, pricer. | Data manager, Charting & analyse, Strategy studio |
| **Risk manager** | Suivre en temps réel les expositions, le P&L et les limites ; définir les contrôles pré-trade ; analyser l'activité a posteriori. | Trading & monitoring (vues risque), Charting & analyse |

Un même utilisateur peut cumuler plusieurs profils. Pour le MVP, l'application ne gère ni comptes ni rôles.

---

## 3. Périmètre

### 3.1 Cible à terme

| Dimension | Cible |
|---|---|
| Classes d'actifs | Actions, ETF, futures, options, forex, matières premières, produits structurés. **Pas de crypto.** |
| Marchés | Toutes zones géographiques (Europe, Amériques, Asie-Pacifique), marchés organisés et **OTC** |
| Granularité des données | Carnet complet (L2/L3), ticks (trades + BBO), barres (seconde, minute, jour…), référentiel et fondamentaux |
| Historique | Conservation complète, sans purge |
| Exécution | Simulée, API brokers, FIX (broker / DMA), RFQ pour l'OTC |
| Déploiement | Mono-poste : chaque poste est autonome (données, calcul, exécution) |
| Systèmes | **Windows et Linux, en parité complète**, interface comprise |

### 3.2 Univers du MVP

| Dimension | MVP |
|---|---|
| Classes d'actifs | **Actions (et ETF), futures, options, forex** |
| Usage | Recherche et backtest (voir §6) |
| Exécution | Simulée uniquement |
| Stockage | Disque local unique |

### 3.3 Hors périmètre (assumé)

- Crypto-actifs.
- Post-trade (règlement-livraison, back office, comptabilité). Seul l'**audit post-trade** (analyse de l'activité) est couvert.
- Fonctionnement multi-utilisateurs centralisé (serveur partagé, comptes, partage de données entre postes).
- Plugins développés par des tiers : les plugins sont **internes**. Seuls les **connecteurs externes** (data vendors, brokers) peuvent s'appuyer sur un package fourni par le tiers concerné.

---

## 4. Exigences fonctionnelles

Chaque exigence a un identifiant et un jalon (voir §6) : **J1** = MVP, **J2**, **J3**… **Cible** = à terme, sans jalon fixé.

### 4.1 Market data — ingestion et stockage (`DATA`)

| Id | Exigence | Jalon |
|---|---|---|
| DATA-01 | Importer des fichiers locaux (CSV, Parquet…) dans la base de l'application. | J1 |
| DATA-02 | Se connecter à des **API de data vendors** pour l'historique et le temps réel, par connecteurs interchangeables. | J1 (historique, 1 vendor) · J2 (temps réel) |
| DATA-03 | Utiliser le **flux de market data des brokers**. | J3 |
| DATA-04 | **Base locale persistante servant de cache** : toute donnée récupérée à l'extérieur est stockée et n'est plus jamais redemandée, pour réduire les coûts d'appels. | J1 |
| DATA-05 | Stocker des barres et des ticks (trades + BBO). | J1 |
| DATA-06 | Stocker le carnet complet (L2/L3). | J2 |
| DATA-07 | Conserver l'historique **sans limite** de durée ni purge. | J1 |
| DATA-08 | Stocker sur **disque local** pour commencer ; pouvoir passer à plusieurs volumes, un NAS ou un stockage distant **sans refonte** (ajout d'un nouveau backend de stockage). | J1 (local) · Cible (multi-volumes) |
| DATA-09 | **Référentiel d'instruments** : caractéristiques (place, devise, tick size, multiplicateur, échéances, sous-jacent, calendriers de cotation), identifiants multiples (ISIN, ticker, code vendor). | J1 |
| DATA-10 | Événements et fondamentaux : opérations sur titres, dividendes, splits, rolls de futures. | J1 (OST, rolls) · J2 (fondamentaux) |
| DATA-11 | Données de marché dérivées pour le pricing : courbes de taux, de dividendes, surfaces de volatilité. | J1 |
| DATA-12 | Contrôle qualité : détection de trous, doublons, valeurs aberrantes ; rapport de qualité par série. | J1 |
| DATA-13 | Agrégation à la volée (ticks → barres de toute période, barres en volume ou en ticks). | J1 |
| DATA-14 | Rejouer n'importe quel historique comme un flux temps réel (base de la continuité backtest → live). | J1 |

### 4.2 Recherche et analyse (`ANA`)

| Id | Exigence | Jalon |
|---|---|---|
| ANA-01 | Graphiques interactifs et fluides sur de gros volumes : chandeliers, lignes, volumes, multi-séries, multi-échelles. | J1 |
| ANA-02 | Bibliothèque d'indicateurs techniques et statistiques standard, utilisable à la fois dans les graphiques et dans les stratégies (mêmes implémentations). | J1 |
| ANA-03 | Visualisation du carnet et des ticks (profondeur, heatmap de carnet, time & sales). | J2 |
| ANA-04 | Statistiques et analyses : distributions, corrélations, régressions, saisonnalités, cointégration. | J1 (base) · J2 |
| ANA-05 | Superposer sur les graphiques les ordres, exécutions et signaux issus d'un backtest ou du live. | J1 |
| ANA-06 | Environnement d'analyse de type notebook, via Python (voir STRAT-04). | J2 |

### 4.3 Pricing (`PRC`)

Le pricing est **développé en interne**. Les librairies externes (QuantLib…) servent uniquement de **référence de validation dans les tests**, jamais de dépendance à l'exécution.

| Id | Exigence | Jalon |
|---|---|---|
| PRC-01 | Options vanilles européennes et américaines : Black-Scholes, Black-76, Garman-Kohlhagen (FX), arbres binomiaux. | J1 |
| PRC-02 | Grecs (analytiques et numériques) et volatilité implicite. | J1 |
| PRC-03 | Construction de courbes de taux et de courbes forward FX. | J1 |
| PRC-04 | Surfaces de volatilité : construction, interpolation, calibration (SVI, SABR). | J1 (construction) · J2 (calibration) |
| PRC-05 | Exotiques et produits structurés (barrières, autocalls, path-dependent) : Monte Carlo, EDP, modèles Heston et volatilité locale. | J4 |
| PRC-06 | Chaque modèle est validé contre une référence (formule fermée, littérature, QuantLib) par des tests automatisés. | J1 |

### 4.4 Stratégies — écriture (`STRAT`)

| Id | Exigence | Jalon |
|---|---|---|
| STRAT-01 | Écrire des stratégies en **C#, compilées à chaud** dans l'application (sans redémarrage), avec coloration, autocomplétion et diagnostics. | J1 |
| STRAT-02 | **Une stratégie s'exécute sans modification** en backtest, en trading simulé et en live. | J1 (principe posé dès le MVP) |
| STRAT-03 | API de stratégie unique : abonnement aux données, indicateurs, envoi et gestion des ordres, positions, paramètres, état, journalisation. | J1 |
| STRAT-04 | **Python pour le prototypage** : module **optionnel et isolé** (l'application fonctionne sans Python installé), jamais sur le chemin critique. Les prototypes validés sont portés en C# pour la production. | J2 |
| STRAT-05 | **Éditeur visuel** de stratégies simples par assemblage de **briques standardisées** (signaux, filtres, sizing, gestion de sortie), avec possibilité de mélanger visuel et code. | J3 |
| STRAT-06 | Bibliothèque de briques communes réutilisables (indicateurs, règles d'entrée et de sortie, money management), partagée par le code et l'éditeur visuel. | J1 (base) · J3 |
| STRAT-07 | Versionnement des stratégies et rattachement de chaque résultat (backtest, live) à la version exacte du code et des paramètres. | J1 |

### 4.5 Backtest (`BT`)

Le **niveau de réalisme s'adapte au type de stratégie** (systématique lente, low latency, statistique, large univers…). L'utilisateur choisit le moteur et le modèle d'exécution adaptés.

| Id | Exigence | Jalon |
|---|---|---|
| BT-01 | **Moteur événementiel** rejouant barres et ticks, qui exécute la stratégie exactement comme en live. | J1 |
| BT-02 | Rejeu au niveau du **carnet** : position dans la file d'attente, exécutions partielles, latences simulées. | J2 |
| BT-03 | **Moteur vectorisé** rapide pour le screening d'idées sur barres. | J1 |
| BT-04 | Modèles de coûts réalistes et paramétrables : commissions, spread, slippage, impact de marché. | J1 |
| BT-05 | Contraintes réelles : marges, financement, emprunt de titres, rolls de futures, OST, exercice et expiration des options. | J1 (rolls, OST, expirations) · J2 |
| BT-06 | Portefeuille multi-stratégies, multi-actifs, multi-devises. | J1 |
| BT-07 | Rapport de performance complet : P&L, rendement, Sharpe, Sortino, drawdowns, turnover, statistiques des trades, exposition, analyse par période. | J1 |
| BT-08 | Reproductibilité : un backtest relancé avec les mêmes données, code et paramètres donne un résultat identique. | J1 |
| BT-09 | Comparaison de plusieurs backtests côte à côte. | J1 |

### 4.6 Optimisation et validation (`OPT`)

| Id | Exigence | Jalon |
|---|---|---|
| OPT-01 | Recherche de paramètres : grille, aléatoire, algorithme génétique, bayésienne. | J1 (grille, aléatoire) · J2 |
| OPT-02 | Lutte contre le surapprentissage : walk-forward, validation croisée temporelle, Monte Carlo, tests de robustesse, deflated Sharpe ratio. | J1 (walk-forward) · J2 |
| OPT-03 | Optimisation de portefeuille : Markowitz, risk parity, Kelly, sous contraintes. | J2 |
| OPT-04 | Calcul **multi-thread**, et **multi-process** si nécessaire, pour exploiter toute la machine. | J1 (multi-thread) · J2 |
| OPT-05 | Visualisation des résultats : surfaces de paramètres, stabilité, distribution des performances. | J1 |

### 4.7 Trading et exécution (`TRD`)

| Id | Exigence | Jalon |
|---|---|---|
| TRD-01 | **Exécution simulée (paper trading)** sur flux temps réel ou rejoué, avec les mêmes modèles d'exécution que le backtest. | J2 |
| TRD-02 | Connexion aux **API brokers** (retail/pro). | J3 |
| TRD-03 | Connexion **FIX** (broker, DMA). | J3 |
| TRD-04 | Ajouter un broker ou un marché doit être **simple** : un nouveau connecteur suffit, sans toucher au cœur. | J2 (principe) |
| TRD-05 | Types d'ordres : marché, limite, stop, stop-limite, validités (jour, GTC, IOC, FOK), ordres liés (OCO, bracket). | J2 |
| TRD-06 | Gestion manuelle : ticket d'ordre, modification et annulation, fermeture de positions. | J2 |
| TRD-07 | Pilotage des stratégies live : démarrer, mettre en pause, arrêter, modifier les paramètres ; **kill switch** global et par stratégie. | J2 |
| TRD-08 | RFQ / OTC pour le FX et les produits structurés. | J4 |
| TRD-09 | Rapprochement de l'état interne (ordres, positions) avec celui du broker. | J3 |

### 4.8 Risque et P&L (`RSK`)

| Id | Exigence | Jalon |
|---|---|---|
| RSK-01 | **Contrôles pré-trade** sur chaque ordre, en simulé comme en live : taille, notionnel, position max, collars de prix, fat-finger, fréquence d'ordres. | J2 |
| RSK-02 | **P&L temps réel** réalisé et latent, par stratégie, instrument, devise. | J2 |
| RSK-03 | **Risque de portefeuille** : expositions, grecs agrégés, sensibilités, VaR / Expected Shortfall, stress tests et scénarios. | J2 (expositions, grecs) · J3 |
| RSK-04 | **Audit pour l'analyse post-trade** : journal complet et horodaté des décisions de stratégie, ordres, exécutions et actions manuelles, exploitable pour analyser l'activité. | J2 |
| RSK-05 | Attribution du P&L. | J3 |
| RSK-06 | Analyse des coûts d'exécution (slippage réel vs modélisé), pour mesurer l'écart backtest/live. | J3 |

### 4.9 Monitoring et alertes (`MON`)

| Id | Exigence | Jalon |
|---|---|---|
| MON-01 | Supervision des stratégies : état, santé, dernier signal, erreurs, latences. | J2 |
| MON-02 | Supervision technique : état des connexions data et brokers, débit, latence, ressources machine. | J2 |
| MON-03 | **Alertes configurables** (prix, indicateurs, risque, incidents de stratégie ou de connexion) : visuelles et sonores. | J2 |
| MON-04 | Notifications externes (e-mail, mobile). | Cible |
| MON-05 | Journal applicatif consultable et filtrable dans l'interface. | J1 |

### 4.10 Interface et expérience utilisateur (`UX`)

| Id | Exigence | Jalon |
|---|---|---|
| UX-01 | Interface **structurée en plugins** : Data manager, Charting & analyse, Strategy studio, Trading & monitoring. | J1 (sauf Trading & monitoring : J2) |
| UX-02 | **Dashboards personnalisables** : composition libre de vues issues des différents plugins. | J1 |
| UX-03 | **Workspaces dockables** : fenêtres ancrables et détachables, multi-écrans, dispositions sauvegardées et restaurées. | J1 |
| UX-04 | **Liaison entre vues** : sélectionner un instrument ou une stratégie dans une vue met à jour les vues liées (groupes de liaison). | J1 |
| UX-05 | L'interface reste fluide quel que soit le débit de données : aucune opération longue ne bloque l'affichage. | J1 |
| UX-06 | Thèmes clair et sombre. | J1 |

---

## 5. Exigences non fonctionnelles

| Id | Exigence | Jalon |
|---|---|---|
| NF-01 | **Latence** : moins de **10 ms** entre la réception d'un tick et l'envoi de l'ordre correspondant ; viser la **microseconde** sur le chemin critique interne (traitement du tick, décision de la stratégie, contrôles pré-trade). | J2 (mesure) · J3 (objectif tenu en live) |
| NF-02 | **Mesurabilité de la latence** : chaque étape du chemin critique est horodatée et mesurable. | J2 |
| NF-03 | **Débit** : ingestion et rejeu capables d'absorber le carnet L2/L3 de plusieurs instruments liquides sans perte. Valeur cible à chiffrer (voir §8). | J2 |
| NF-04 | **Multiplateforme** : Windows et Linux en **parité complète**, interface comprise. | J1 |
| NF-05 | **Mono-poste** : l'application fonctionne entièrement sur un seul poste, sans serveur. | J1 |
| NF-06 | **Dépendances minimales** : privilégier les développements internes ; toute dépendance externe est justifiée et isolée derrière une abstraction. Les connecteurs externes peuvent dépendre du package de leur fournisseur. | J1 |
| NF-07 | **Extensibilité** : ajouter un connecteur (data, broker), un backend de stockage, un modèle de pricing ou un plugin sans modifier le cœur. | J1 |
| NF-08 | **Sécurité différée, mais prévue** : aucune fonction de sécurité dans le MVP, mais des points d'insertion dès l'architecture : fournisseur de secrets, journal d'audit en ajout seul, contrôle d'accès. | J1 (abstractions) · Cible (implémentations) |
| NF-09 | **Robustesse** : une stratégie ou un plugin défaillant ne fait pas tomber l'application ; reprise après crash sans perte de l'état des ordres et positions. | J2 |
| NF-10 | **Reproductibilité** : backtests et calculs déterministes à données, code et paramètres identiques. | J1 |
| NF-11 | **Qualité** : tests automatisés systématiques, en particulier pour le pricing (contre des références) et le moteur de backtest. | J1 |
| NF-12 | **Préparation à la commercialisation** (différée) : licences, éditions, protection de la propriété intellectuelle des stratégies, conformité réglementaire (MiFID II, RTS 6). | Cible |

---

## 6. Feuille de route

| Jalon | Objectif | Contenu principal |
|---|---|---|
| **J1 — MVP : recherche et backtest** | Un quant peut importer des données, les analyser, écrire une stratégie C#, la backtester, l'optimiser et lire un rapport de performance. | Stockage local et cache, import fichiers + 1 data vendor historique, référentiel, barres et ticks ; charting et indicateurs ; pricing vanille, courbes, surfaces ; strategy studio C# ; backtest événementiel et vectorisé ; optimisation de base ; workspaces, dashboards, vues liées. Univers : actions, futures, options, forex. |
| **J2 — Trading simulé et monitoring** | Les stratégies tournent en paper trading sur un flux temps réel, supervisées et sous contrôle de risque. | Temps réel vendor, carnet L2/L3, backtest au niveau carnet ; exécution simulée, ordres, kill switch ; risque pré-trade, P&L temps réel, audit ; monitoring et alertes ; Python ; optimisation avancée. |
| **J3 — Trading live** | Les stratégies tournent en réel chez un broker, avec la latence cible. | Connecteurs API broker et FIX, flux broker, rapprochement ; objectif de latence tenu ; VaR, stress tests, attribution ; analyse des coûts d'exécution ; éditeur visuel. |
| **J4 — Couverture complète** | Tout l'univers cible. | Matières premières, produits structurés, OTC et RFQ ; pricing exotique ; toutes zones. |
| **Cible — Commercialisation** | Produit vendable. | Sécurité, licences, conformité, stockage multi-volumes, notifications externes. |

---

## 7. Hypothèses et risques

| # | Hypothèse ou risque | Conséquence et réponse |
|---|---|---|
| R1 | Le périmètre cible est très large pour un développeur seul. | Livrer par jalons utilisables ; ne rien développer au-delà du jalon en cours, mais ne pas fermer la porte au suivant. |
| R2 | Le coût des données (vendors, carnet L2/L3 toutes places) peut être élevé. | Le cache local (DATA-04) n'interroge jamais deux fois la même donnée ; l'univers ingéré est choisi par l'utilisateur. |
| R3 | La volumétrie sans purge dépassera un disque local. | Disque local d'abord ; abstraction de stockage pour brancher des volumes supplémentaires sans refonte (DATA-08). |
| R4 | La latence microseconde est difficile à atteindre dans une application desktop .NET avec interface. | Chemin critique isolé de l'interface et conçu pour éviter allocations et contentions ; latence mesurée en continu (NF-02). L'architecture devra le traiter en priorité. |
| R5 | La parité Windows/Linux avec une interface riche restreint le choix des composants graphiques. | À traiter dans le document d'architecture (choix du framework d'interface). |
| R6 | Le pricing développé en interne demande un effort de validation important. | Tests systématiques contre des références (PRC-06). |
| R7 | Repousser la sécurité peut coûter cher à rattraper. | Points d'insertion prévus dès J1 (NF-08). |

---

## 8. Questions ouvertes

À trancher au fil de l'eau, au plus tard au début du jalon concerné.

1. **Data vendor du MVP** : quel fournisseur pour l'historique (J1) puis le temps réel (J2) ? Le choix dépend du coût et de la couverture des quatre classes d'actifs du MVP. *Historique J1 tranché le 21/12/2026 : Polygon / Massive. Le temps réel (J2) reste ouvert.*
2. **Premier broker** (J3) : lequel, et via API ou FIX ?
3. **Places prioritaires** pour le MVP : quelles bourses pour les actions, futures et options ?
4. **Cibles chiffrées de débit** (NF-03) : nombre d'instruments suivis simultanément, messages par seconde à absorber, durée maximale acceptable d'un backtest type.
5. **Configuration matérielle de référence** du poste (cœurs, RAM, disques) pour calibrer les objectifs de performance.

---

## 9. Journal des décisions

| Date | Décision |
|---|---|
| 17/12/2026 | Cible : usage personnel et petite équipe, trajectoire commerciale à terme. |
| 17/12/2026 | Profils : traders systématiques et low latency, quants, risk managers. |
| 17/12/2026 | Mono-poste uniquement, pas de serveur partagé. |
| 17/12/2026 | Toutes classes d'actifs sauf crypto, toutes zones et OTC. MVP : actions, futures, options, forex. |
| 17/12/2026 | Latence : 10 ms tick → ordre, microseconde visée sur le chemin critique. |
| 17/12/2026 | Données : API vendors, flux brokers, fichiers ; base locale persistante utilisée comme cache. Toutes granularités, historique sans limite, sur disque local d'abord, extensible ensuite. |
| 17/12/2026 | Exécution : simulée d'abord, puis API brokers et FIX ; ajout de connecteurs facile. |
| 17/12/2026 | Stratégies : C# compilé à chaud ; Python optionnel et isolé pour le prototypage ; éditeur visuel à briques standard. |
| 17/12/2026 | Pricing développé en interne ; librairies externes uniquement comme référence de validation. |
| 17/12/2026 | Sécurité différée, avec des points d'insertion dès l'architecture. |
| 17/12/2026 | Plugins internes uniquement ; dépendances externes minimales, tolérées pour les connecteurs. |
| 17/12/2026 | Windows et Linux en parité complète. |
| 17/12/2026 | MVP : recherche et backtest. Différenciation : continuité de la recherche au live, et ergonomie. |
| 21/12/2026 | Premier fournisseur de données historiques : Polygon / Massive. |
| 21/12/2026 | Historique local de market data en fichiers Parquet, conçu pour migrer plus tard vers une base de données sans toucher au reste de l'application. Une série par fournisseur, dont la provenance est conservée. |
| 21/12/2026 | Les processus demandent l'historique au Host par le bus, qui annonce chaque jour prêt ; ils lisent ensuite les données dans les fichiers, sans qu'elles transitent par le bus. Le dossier de données se déplace par une copie relançable (`migrate-history`). |
| 22/12/2026 | L'historique se demande par symbole Njord, lu à une date. Il remonte au-delà de la vie du ticker, sous les anciens noms de l'instrument, raccordés aux jours de changement ; l'ajustement des opérations sur titres se fait à la demande. Un symbole absent du référentiel est refusé, jamais importé d'office. |
| 22/12/2026 | Splits et dividendes sont récupérés et complétés à chaque chargement d'historique, au plus une fois par jour, et par une commande de l'utilisateur ; les deux suivent le même traitement. À la lecture, une série se demande brute, ajustée des changements de capital, ou dividendes compris. Un split ajuste aussi les volumes. La référence est par défaut le jour du dernier prix lu, qui reste réel. |
| 23/12/2026 | Le moteur de backtest est construit avant le scripting, puis les deux sont intégrés. Première version : barres, trades et quotes, toutes les classes d'actifs. Règles de marché en configuration, avec exceptions par instrument. |
