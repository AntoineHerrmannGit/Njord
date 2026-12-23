# Njord — Architecture logicielle

| | |
|---|---|
| **Statut** | Version 1, issue de l'atelier d'architecture du 17/12/2026 |
| **Entrée** | [01-cadrage-business.md](01-cadrage-business.md) : les identifiants d'exigences (`DATA-04`, `NF-01`…) y renvoient. |
| **Diagrammes** | Dossier [diagrams/](diagrams/), au format Graphviz DOT : `architecture-logicielle.dot` (projets et références), `runtime-00` à `runtime-05` (vue d'ensemble, market data, recherche et analyse, scripting et backtest, optimisation, trading live). |
| **Usage** | Guideline d'implémentation. Toute dérogation à une décision de ce document est consignée dans le journal des décisions (§16). |

---

## 1. Principes directeurs

1. **Une stratégie, un code, trois modes.** Backtest, trading simulé et live exécutent le même code de stratégie avec les mêmes composants. Seuls changent les adaptateurs branchés : source de données, horloge, lieu d'exécution.
2. **Le hot path est sacré.** Le chemin tick → stratégie → risque → ordre vit dans un seul processus, ne traverse aucun IPC, n'alloue pas de mémoire et ne bloque jamais (`NF-01`).
3. **Hexagonal par modules.** Un noyau de domaine pur et des modules métier qui exposent des **ports** (interfaces). Connecteurs, stockage et interface sont des **adaptateurs** remplaçables.
4. **Dépendances minimales.** Tout ce qui est cœur de métier est développé en interne. Une dépendance externe est justifiée, isolée derrière une abstraction et listée au §14 (`NF-06`).
5. **Tout est un événement.** Les ordres, exécutions et actions sont des événements journalisés. L'état (positions, P&L) en est dérivé : l'audit, la reprise après crash et le rejeu en découlent naturellement.
6. **Ouvert à l'extension, fermé à la modification.** Ajouter un connecteur, un backend de stockage, un modèle de pricing ou un plugin ne modifie pas le cœur (`NF-07`).

---

## 2. Vue d'ensemble

### 2.1 Processus

```mermaid
flowchart LR
    subgraph UI["Processus UI (Avalonia)"]
        Plugins["Plugins d'interface<br/>Data manager · Charting · Strategy studio · Trading & monitoring"]
    end

    subgraph Host["Processus Host"]
        Services["Services<br/>Data · Référentiel · Persistance · Pricing · Monitoring · Supervision"]
        Connectors1["Connecteurs data<br/>(historique)"]
    end

    subgraph Live["Processus Live (hot path)"]
        Pipeline["Pipeline Disruptor<br/>Feed → Carnet → Stratégies → Risque → Routage"]
        Connectors2["Connecteurs temps réel<br/>data + brokers"]
    end

    subgraph Workers["Workers (à la demande)"]
        BT["Backtests · Optimisation"]
    end

    Py["Processus Python<br/>(optionnel)"]

    Bus{{"Message bus maison<br/>named pipes / sockets Unix"}}

    UI <--> Bus
    Host <--> Bus
    Live <--> Bus
    Host <-- "entrée / sortie standard" --> Workers
    Py <--> Bus
    Connectors2 <--> Pipeline
```

| Processus | Rôle | Cycle de vie | Jalon |
|---|---|---|---|
| **UI** | Interface Avalonia, plugins d'interface. Ne fait aucun calcul métier lourd. | Lancé par l'utilisateur ; démarre le Host s'il ne tourne pas. Peut être fermé ou planter sans effet sur les autres processus. | J1 |
| **Host** | Services partagés : ingestion et stockage de market data, référentiel, persistance, pricing à la demande, monitoring, supervision des workers. Lance et surveille les workers. | Démarré par l'UI ou en mode headless (service). | J1 |
| **Live** | Le **hot path complet** : connecteurs temps réel (data et brokers), carnet, stratégies live, risque pré-trade, gestion des ordres, journal d'événements. | Processus dédié et indépendant. Il continue de trader si l'UI ou le Host tombent. Il reprend son état en rejouant son journal. | J2 |
| **Workers** | Backtests et optimisation, un processus par lot de calcul. Isolent les stratégies non fiables et exploitent tous les cœurs (`OPT-04`). | Créés à la demande par le Host, détruits en fin de tâche. Ils ne sont pas sur le bus : le Host leur parle par leurs entrée et sortie standard et relaie sur le bus ([04-protocole-bus.md](04-protocole-bus.md) §13). | J1 |
| **Python** | Prototypage et notebooks via un client du bus (`STRAT-04`). | Optionnel, lancé par l'utilisateur. | J2 |

Tous les processus tournent sur le même poste (`NF-05`). En J1, la topologie se limite à UI, Host et Workers.

### 2.2 Ce qui passe par le bus, et ce qui n'y passe pas

| Passe par le bus | Ne passe **jamais** par le bus |
|---|---|
| Commandes de l'UI (lancer un backtest, démarrer une stratégie, envoyer un ordre manuel) | Le chemin tick → stratégie → risque → ordre dans Live |
| Flux d'affichage vers l'UI (prix, ordres, positions, P&L), **dédoublonnés et limités en fréquence** | Les échanges entre étapes du pipeline Disruptor |
| Requêtes de données entre processus (historique, référentiel, résultats) | La lecture en masse de market data : les workers et Python lisent directement les fichiers du store |
| Événements de monitoring, alertes, journaux | |

---

## 3. Message bus

Bus **développé en interne** (`ADR-002`), sans dépendance externe.

| Aspect | Décision |
|---|---|
| Transport | Local uniquement : **sockets Unix sur les deux systèmes** (Windows 10 1803 et plus, Linux), une seule implémentation derrière l'abstraction `IBusConnector` / `IBusConnection` (`SocketBusRouter` dans le Host, `SocketBusConnector` dans chaque processus). Messages préfixés par leur longueur, lus avec `System.IO.Pipelines`. Socket par défaut dans le dossier local de l'application (`%LOCALAPPDATA%\Njord\bus.sock`, `~/.local/share/Njord/bus.sock`), configurable. Un transport TCP pourra être ajouté plus tard sans changer le reste. |
| Topologie | Le Host (`Njord.Host`) porte le **routeur** du bus : chaque processus s'y connecte par un `BusClient`, après une poignée de main qui vérifie qu'il déclare exactement les mêmes catalogues de contrats que l'installation ; un second Host sur le même socket refuse de démarrer. Les services internes au Host passent par un connecteur interne du routeur, sans socket. Un routeur en mémoire (`InMemoryBusHub`) relie des clients d'un même processus par le même chemin, sérialisation comprise : il sert aux tests et à l'intérieur d'un processus. Live dispose aussi d'un canal direct avec l'UI pour rester pilotable si le Host tombe (commandes critiques : kill switch, arrêt de stratégie). |
| Patterns | *Publish/subscribe* par sujet (topics hiérarchiques, ex. `md.bar.{instrumentId}`, `live.order.{strategyId}` ; motifs avec `*` pour un segment et `>` pour la fin), *request/response* avec corrélation et timeout, *commandes* avec accusé de réception (`CommandAcknowledgement`). Un événement va à tous les abonnés concernés ; une commande ou une requête va à **un seul** gestionnaire, choisi à tour de rôle, ce qui répartit le travail entre workers. Une commande ou une requête sans destinataire reçoit aussitôt une réponse d'échec. Absence de destinataire, délai dépassé et échec du gestionnaire sont des résultats attendus (`RequestResult`), pas des exceptions. Chaque abonnement a sa file et appelle son gestionnaire un message à la fois, dans l'ordre. |
| Sérialisation | **Binaire maison**, sans réflexion, en deux parties. Une **enveloppe** binaire (type de message, nature, sujet, numéro de séquence, corrélation, horodatage), seule lue par le routeur : le bus ne connaît aucun message et ne transporte que des octets opaques accompagnés d'un identifiant de type. Un **contenu** sérialisé par `Njord.Serialization`, sérialiseur **générique** qui ne connaît aucun message : un générateur Roslyn maison (`Njord.Serialization.Generators`) écrit à la compilation le sérialiseur de chaque type marqué `[BusMessage]`, en décomposant **récursivement** ses membres (primitifs, chaînes, énumérations, nullables, listes, autres messages, et tout type reconstruit par un constructeur public dont les paramètres correspondent à ses propriétés). Les types qui ne se décomposent pas passent par un convertisseur enregistré (`IBusConverter<T>`). Aucun code manuel par message, aucune allocation pour un message de taille fixe, erreurs de contrat signalées à la compilation. Conçu pour un trafic élevé dès J1. Le bus ne persiste rien : pas de version de schéma par message ; tous les processus d'une installation partagent les mêmes contrats, vérifiés à la connexion par l'empreinte du catalogue généré. Format détaillé : [04-protocole-bus.md](04-protocole-bus.md). |
| Contrats | Tous les messages sont déclarés dans un projet `Njord.Contracts`, partagé par tous les processus ; leurs identifiants de type sont regroupés dans `BusMessageTypeIds`. |
| Contre-pression | Les flux d'affichage sont **conflatés** (`DeliveryMode.LatestPerTopic`) : seule la dernière valeur **par sujet** est conservée si le consommateur est lent, le sujet portant la clé métier (ex. `md.quote.1842`). L'UI ne peut donc jamais ralentir un producteur. Les commandes et événements métier ne sont jamais conflatés. Côté routeur, chaque connexion a sa file d'envoi : un client lent ne bloque ni le routeur ni les autres ; cette file est non bornée pour le moment, une borne viendra avec la fiabilité. |
| Fiabilité | Reconnexion automatique (abonnements redéclarés, envoi hors connexion refusé explicitement : [04-protocole-bus.md](04-protocole-bus.md) §9.7), heartbeats, détection de processus mort (heartbeat après 5 s de silence, mort après 1 min, 30 min sous débogueur : [04-protocole-bus.md](04-protocole-bus.md) §9.6). Files d'envoi bornées (64 Mio et 100 000 messages par connexion) : le routeur déconnecte un client trop lent, un client attend qu'il y ait de la place (§9.8). **Aucune persistance sur disque** : la source de vérité reste le journal d'événements du service propriétaire. Le routeur garde en mémoire un **tampon de rejeu** limité (1 000 événements par sujet, 256 Mio et 5 min en tout) ; chaque événement porte l'identité de son producteur et un numéro de séquence par producteur et par sujet. C'est le client qui détecte ses trous (saut de numéros, reconnexion) et redemande ce qui lui manque, selon la stratégie de rattrapage de chaque abonnement ; ce que le tampon n'a plus lui est signalé, et il demande alors un *snapshot* au service propriétaire ([04-protocole-bus.md](04-protocole-bus.md) §9.9). Les commandes et les requêtes attendent la reconnexion et sont renvoyées, dans leur délai, si la connexion est perdue avant la réponse ; l'identifiant de la commande sert de clé d'idempotence : le bus du gestionnaire écarte les copies pendant 10 min, et un service à effet durable vérifie aussi la clé dans son propre état ([04-protocole-bus.md](04-protocole-bus.md) §9.10). Ordre garanti par producteur et par sujet. |

---

## 4. Hot path (processus Live)

### 4.1 Pipeline

Implémentation **maison d'anneaux de type Disruptor** (`ADR-003`) : buffers circulaires pré-alloués, séquences sans verrou, un thread dédié par étape.

```mermaid
flowchart LR
    Feed["Feed handlers<br/>(connecteurs data)"] --> R1[(Ring entrée)]
    R1 --> Norm["Normalisation<br/>+ carnet"]
    Norm --> Strat["Stratégies"]
    Strat --> Risk["Risque pré-trade"]
    Risk --> OMS["OMS + routage"]
    OMS --> Venue["Connecteurs broker / FIX<br/>ou venue simulée"]
    Venue -- "accusés, exécutions" --> R1
    R1 -.-> J["Journal d'événements<br/>(consommateur hors chemin critique)"]
    R1 -.-> Pub["Publication bus<br/>(conflatée)"]
```

### 4.2 Règles du hot path

- **Zéro allocation en régime établi** : événements sous forme de `struct` dans les slots pré-alloués de l'anneau, pools d'objets, aucun LINQ, aucune closure, aucun `async`, aucune chaîne formatée.
- **Aucune I/O synchrone** : le journal, la publication sur le bus et les logs sont des **consommateurs** de l'anneau, exécutés sur leurs propres threads.
- **Threads dédiés** à attente active configurable (*busy-spin*, *yield* ou *blocking*), avec affinité CPU quand l'OS le permet.
- **GC** : Server GC, mode `SustainedLowLatency` pendant les séances de trading, heap pré-dimensionné.
- **Instrumentation** : chaque étape horodate l'événement (compteur haute résolution). Les latences par étape sont agrégées hors du chemin critique (`NF-02`).
- **Mesure continue** : des benchmarks BenchmarkDotNet surveillent la latence et les allocations de chaque étape et échouent en cas de régression.

### 4.3 Mode déterministe

Chaque étape du pipeline est un **handler pur**, indépendant de la façon dont il est appelé. Le même enchaînement de handlers tourne de deux manières :

- **Live** : un thread par étape, reliés par les anneaux ;
- **Replay** (backtest, rejeu) : appel **séquentiel et mono-thread** des mêmes handlers, piloté par l'horloge simulée.

C'est la garantie centrale de continuité entre backtest et live (`STRAT-02`) et de reproductibilité (`BT-08`, `NF-10`).

---

## 5. Continuité entre backtest, simulation et live

| Port | Backtest (Worker) | Trading simulé (Live) | Live (Live) |
|---|---|---|---|
| `IClock` | Horloge simulée, avancée par les événements | Horloge réelle | Horloge réelle |
| `IMarketDataFeed` | Rejeu depuis le store | Flux temps réel (vendor) | Flux temps réel (vendor ou broker) |
| `IExecutionVenue` | Venue simulée (modèles de remplissage et de coûts) | Venue simulée (mêmes modèles) | Connecteur broker / FIX |
| `IEventJournal` | En mémoire ou fichier de résultat | Fichier journal | Fichier journal |
| Pipeline | Mode replay | Mode live | Mode live |

La stratégie, les indicateurs, le risque pré-trade et l'OMS sont **les mêmes composants** dans les trois colonnes.

### 5.1 Moteur de backtest (décision du 23/12/2026)

Le moteur est construit avant l'écriture des stratégies en script, et sans en dépendre : il ne connaît que le port d'un **agent**, qui reçoit des événements et envoie des ordres. Les scripts s'y brancheront par un adaptateur.

- **Une boucle, un thread.** Les événements de toutes les séries (barres, trades, quotes), des séances et des opérations sur titres sont fusionnés dans l'ordre où ils sont **connus** : une barre à sa clôture. À instant égal, un ordre fixe les départage.
- **Rejeu** (`MarketReplay`, `Njord.Backtest`) : une barre est connue à sa fin ; un trade ou une quote à sa réception, jamais avant l'événement précédent de sa série. À instant égal : barres, fermetures de séance, échéances, opérations sur titres, ouvertures, quotes, trades ; puis l'ordre des séries dans le plan. Une barre qui finit à la clôture précède donc la fermeture. Les séances viennent des calendriers des instruments (§7.2). Une opération sur titres prend effet à minuit, heure du marché, le jour de son ex-date (`ScheduledCorporateAction`) : avant les prix d'avant-séance, déjà ajustés, mais jamais avant minuit UTC, où la barre journalière de la veille est connue, ni après l'ouverture. Une échéance (`ScheduledExpiry`) est traitée à la fin du dernier jour de négociation, ou à la fin de la barre alors en cours : avec des barres journalières, le dernier prix n'est connu qu'à minuit UTC.
- **Lecture en avance** : le jour suivant de chaque série est lu sur un autre thread pendant que la boucle rejoue le jour courant ; au plus deux jours par série en mémoire. Mesure de la fusion seule, données en mémoire : 15 ns par événement (4 millions de trades et quotes d'un titre), 47 ns avec 100 séries de barres, sans allocation notable (`MarketReplayBenchmarks`, Ryzen 9 9900X).
- **Préparation** (`ReplayPreparation`) : tous les jours de toutes les séries doivent être dans l'historique local à la date de connaissance, et complets ; sinon la liste entière de ce qui manque est rendue, sans rien rejouer. Un jour incomplet (le jour en cours) est refusé, car il sera remplacé et le rejeu ne serait pas reproductible (`NF-10`).
- **À chaque donnée, dans cet ordre** : la venue simulée la confronte aux ordres déjà en attente ; le portefeuille enregistre les exécutions ; l'agent reçoit ses exécutions, puis la donnée ; ses nouveaux ordres sont contrôlés et mis en attente. Un ordre ne s'exécute donc jamais sur la donnée qui l'a provoqué.
- **Signal et exécution séparés** : la série qui exécute les ordres d'un instrument se choisit indépendamment de celles que l'agent regarde.
- **Venue simulée** (`SimulatedVenue`, `Njord.Execution`) : confronte la donnée d'exécution de chaque instrument à ses ordres en attente. Un ordre ne rencontre qu'une donnée **commencée après son arrivée** (envoi ou modification, plus un délai réglable), pendant une séance, avant la fin de sa validité : une barre déjà en cours ne compte pas. Les annulations sont immédiates.
- **Remplissage** (`IFillModel`, `StandardFillModel`, réglages `FillSettings`) :
  - ordre au marché : premier prix de la barre ou du trade, avec slippage (un tick par défaut, plus une fraction du prix si elle est réglée) ; sur des quotes, le prix affiché en face, sans slippage, car l'écart est réellement payé ;
  - ordre limité en attente : à son prix, si le marché le dépasse d'un pas (par défaut) ou le touche (réglage) ; meilleur que le marché à son arrivée, il prend le prix du marché, jamais pire que sa limite ;
  - stop : à son prix, ou à l'ouverture si la barre ouvre au-delà ; un stop-limite dont la limite est dépassée au déclenchement attend la donnée suivante, car le trajet dans la barre est inconnu ;
  - dans une barre, l'ouverture passe d'abord, puis les stops, puis les limites : si un stop et un objectif sont atteints, le cas défavorable est retenu. Chaque exécution est annoncée aussitôt, donc la stratégie peut annuler l'autre ordre à temps ;
  - quantité : sans limite par défaut, ou une part du volume, partagée entre les ordres d'un même sens.
- **Frais** (`ICostModel`, `CommissionModel`) : par ordre, par unité, en fraction de la valeur, avec un minimum par ordre, et taxes à l'achat et à la vente. Un ordre exécuté en plusieurs fois paie autant qu'en une fois. Les frais sont dans l'événement d'exécution, dans la devise de l'instrument. Chaque instrument doit avoir un barème, même gratuit. Pas de modèle d'impact de marché pour l'instant.
- **Prix bruts** : splits et dividendes modifient la position et les liquidités (§6.1).
- **Le Host lance, le Worker calcule** à partir des fichiers locaux, sans réseau ni secret. Une donnée manquante arrête le backtest avant son départ ; elle n'est pas téléchargée d'office. Le manifeste garde les réglages et la date de connaissance des données.
- **Lancement** (`BacktestRunner`, demande JSON : [06-backtest.md](06-backtest.md)) : par la commande `run-backtest` ou par le bus. `BacktestPlanner` trouve les instruments par leur symbole, avec leurs règles de marché ; l'agent vient d'une `ITradingAgentFactory`, choisie par son nom. Le Host donne au Worker son dossier de données et ses règles de marché, pour que les deux aient toujours les mêmes.
- **Instrument présent une partie de la période** (option échue, titre coté ou radié en cours de route) : son historique n'est exigé et lu que pour ces jours.
- **Ordres** (`OrderManager`, `Njord.Execution`) : seul à modifier les ordres. La stratégie envoie, modifie, annule ; la venue accepte, déclenche, exécute, fait expirer. `OrderChecker` refuse ce qu'une venue ne pourrait pas prendre : instrument hors session ou expiré, quantité hors lot, prix hors grille, ordre immédiat sur un marché fermé. Les limites de risque sont un autre contrôle (`Njord.Risk`). Chaque fait est transmis à un `IOrderListener`, qui peut envoyer d'autres ordres aussitôt.
- **Expiration** : décidée par la venue, une fois la donnée confrontée jusqu'à l'heure de fin. Avec des barres journalières, connues après la clôture, un ordre jour doit d'abord être confronté à la barre du jour.
- **Portefeuille** (`TradingPortfolio`, `Njord.Portfolio`) : écoute les exécutions et tient les positions, au coût moyen, et les liquidités par devise de règlement (une action en pence se règle en livres).
  - Une action ou une option est payée en entier et vaut son prix ; un future ne déplace que ses gains et pertes, à la clôture de la position et à chaque fermeture de séance (`SettleFutures`), au dernier prix connu ; une paire de change échange deux devises, qui sont toutes deux dans les liquidités.
  - La valeur totale est donnée dans la devise de départ, aux derniers prix et taux de change connus. Un taux ou un prix manquant est signalé (`PortfolioValuation.IsComplete`), jamais deviné.
  - Règlement immédiat (pas de J+1). Les liquidités peuvent devenir négatives : ni contrôle des fonds, ni intérêts, ni marge, ni coût d'emprunt de titres pour l'instant.
- **Opérations sur titres** (`CorporateActionProcessor`) : un split change le nombre d'actions et le dernier prix en proportion, donc pas la valeur ; la fraction de lot est payée en espèces à ce prix. Un dividende est acquis à l'ex-date, compté dans la valeur, et versé à sa date de paiement ; une position courte le doit. Le coût d'un spin-off reste sur la société mère. Les ordres en attente sont annulés quand le capital change, car leurs prix n'ont plus de sens ; un dividende en espèces les laisse. Bruts de retenue à la source.
- **Fin des dérivés** (`DerivativeProcessor`, `Njord.Portfolio`, réglages `DerivativeSettings`) : chaque événement est transmis à un `IDerivativeListener`.
  - **Échéance** : une option dans la monnaie d'au moins un cent est exercée si elle est détenue, assignée si elle est vendue ; sinon elle expire sans valeur. Une option sur indice est payée en espèces. Un future est soldé à son dernier prix ; s'il prévoit une livraison, il l'est aussi, car Njord ne reçoit jamais la marchandise.
  - **Livraison** : l'option est soldée à sa valeur intrinsèque et le sous-jacent échangé au prix du marché. Les liquidités bougent bien du prix d'exercice, et le résultat de l'option reste sur l'option. Le sous-jacent doit être négociable dans la session, sinon la construction échoue. Une option sur future est traitée avant le future.
  - **Exercice anticipé** : à la demande de la stratégie, pour une option américaine dans la monnaie ; la valeur temps restante est perdue.
  - **Assignation anticipée** : une option d'achat vendue est assignée avant un dividende supérieur à sa valeur temps (réglable). C'est le seul cas simulé : une option de vente très dans la monnaie n'est pas assignée avant l'échéance.
  - **Split du sous-jacent** : le marché remplace l'option par un autre contrat, avec un autre symbole. La position est soldée à son dernier prix et signalée, sans suivre le nouveau contrat.
  - **Limites** : le règlement utilise le dernier prix de la série, pas le prix de règlement officiel ; c'est inexact pour les options SPX et VIX réglées à l'ouverture.
- **Roll** (`FutureRoller`) : aux dates d'un `RollSchedule` (§6.1), deux ordres au marché soldent un contrat et ouvrent le suivant ; le roll paie donc deux fois l'écart et les frais. La stratégie choisit de l'utiliser. Les deux ordres sont indépendants : pas d'ordre combiné pour l'instant.
- **Agent** (`ITradingAgent`, `Njord.Engine`) : apprend chaque événement (barres, trades, quotes, ordres, fins de dérivés, opérations sur titres, séances) et agit par sa session (`ITradingSession` : portefeuille en lecture seule, ordres, exercice, roll). Il ne peut pas distinguer un backtest du live. Les prix restent bruts : il est prévenu d'un split pour corriger ses calculs. Il ne voit que les séries qu'il regarde, pas la série d'exécution si elle est différente.
- **Définition** (`BacktestDefinition`) : instruments, une série de prix par instrument (elle exécute les ordres et valorise la position), séries regardées, période, date de connaissance, liquidités, frais, réglages.
- **Contrôle avant départ** (`BacktestPreparation`) : tous les problèmes sont donnés ensemble : instrument non négociable, prix ou barème absent, sous-jacent d'une option absent, devise sans paire de change pour la valoriser, spin-off vers un instrument absent, historique manquant. Splits et dividendes sont ceux connus à la date de connaissance.
- **Valeur quotidienne** : un point par jour de semaine UTC où il s'est passé quelque chose ; la barre journalière connue à minuit compte pour la veille, samedi pour vendredi, dimanche pour lundi. Une position au vu des quotes vaut le milieu de la fourchette.
- **Statistiques** (`PerformanceAnalysis`, `BT-07`) : rendement, volatilité, Sharpe, Sortino, plus forte baisse, exposition, rotation, rendements mensuels, allers-retours. Conventions : valeurs quotidiennes (une baisse dans la journée ne se voit pas), 252 jours par an, taux sans risque nul. L'exposition d'une option est sa valeur de marché, pas son delta. Une mesure sans signification reste vide ; `IncompleteDays` compte les jours mal valorisés.
- **Résultats** (`IBacktestRunStore`, `Njord.Storage`) : un dossier `runs/<id>/`, jamais remplacé : `equity.parquet`, `trades.json`, `positions.json`, `journal.jsonl` (une ligne par événement), `statistics.json`, puis `manifest.json`, écrit en dernier : un dossier sans manifeste est inachevé.

---

## 6. Modules (architecture hexagonale)

### 6.1 Noyau de domaine — `Njord.Domain`

Aucune dépendance, pas même Microsoft.Extensions. Il contient les types fondamentaux partagés par tous les modules :

- **Temps** : `Timestamp`, un entier 64 bits en nanosecondes UTC (`ADR-010`).
- **Numérique** : `Price` (10⁻⁹) et `Quantity` (10⁻⁶) en virgule fixe 64 bits à échelle globale ; `TickSize` pour valider et arrondir au pas de cotation ; `Notional` (prix × quantité sur 128 bits) (`ADR-009`).
- **Instruments** :
  - `InstrumentId` : identité interne d'un instrument négociable (un titre, sur une place, dans une devise) ; entier dense de 32 bits attribué par le référentiel, jamais réutilisé, utilisable comme index de tableau sur le hot path ; 0 réservé (`None`).
  - `Venue` (MIC, ISO 10383) et `Currency` (ISO 4217) : codes rangés dans un entier de 4 octets, sans chaîne.
  - Identifiants externes : `InstrumentIdentifier` (schéma extensible `IdentifierScheme` : ISIN, FIGI, ticker sur une place, codes vendors et brokers), validés à la construction (chiffres de contrôle ISIN et FIGI). Les codes d'un fournisseur de données forment un schéma nommé d'après sa source (`IdentifierScheme.ForSource` : `MASSIVE` → `I:SPX`).
  - **Symbole Njord** (`NjordSymbol`, `ADR-024`) : le nom d'un instrument pour les utilisateurs de Njord, lisible et indépendant des fournisseurs ; la classe, deux-points, puis un code propre à la classe, en ASCII majuscule et en une seule écriture : `IDX:SPX` (indice S&P 500), `EQ:AAPL.US` et `ETF:SPY.US` (ticker principal et pays ISO 3166 de son marché), `FX:EURUSD` (devise de base puis de cotation), `FUT:ES.2027-03` (produit et mois d'échéance), `OPT:SPXW.2026-12-18.C.6000` (racine cotée de l'option, échéance, C ou P, prix d'exercice dans sa forme la plus courte : `SPX` se règle à l'ouverture, `SPXW` à la clôture ; une option sur action s'écrit avec sa racine et son pays, `OPT:AAPL.US.…`, ou `OPT:AAPL1.US.…` après une OST). Une **famille** (`NjordChain`) désigne d'un coup tous les futures d'un produit (`FUT:ES`) ou toutes les options d'une racine (`OPT:SPXW`, `OPT:AAPL.US`). Un instrument par symbole : SPX, `^GSPC` et `I:SPX` désignent tous l'indice et sont des codes de fournisseurs ; SPY est un autre instrument, le fonds qui le suit. Le symbole est un identifiant daté du schéma `NJORD` : `EQ:FB.US` jusqu'au 8 juin 2022, `EQ:META.US` ensuite, sur le même `InstrumentId`, si bien que l'historique stocké ne change jamais.
  - `IdentifierMapping` : lien daté (`ValidityPeriod`) entre un identifiant externe et un `InstrumentId`, **séparé de l'instrument**. Le référentiel stocke ces liens et résout un identifiant à une date donnée ; le hot path ne résout jamais, il ne voit que des `InstrumentId`.
  - `Instrument` : modèle métier hors hot path (`record`) : identité, nom, place, devise, convention de cotation (`QuoteConvention` : prix, % du pair, rendement, taux, volatilité normale), période de cotation, règles de négociation et caractéristiques par classe d'actifs. La classe d'actifs est déduite des caractéristiques.
  - `TradingRules` (grille de pas de prix `TickTable`, pas de quantité, multiplicateur en `decimal`, calendrier de cotation) : le notionnel vaut prix × quantité × multiplicateur pour toutes les classes. `null` quand l'instrument n'est pas négociable dans Njord : toujours pour un indice, et pour un instrument connu seulement pour la recherche ; le trading refuse un instrument non négociable.
  - **Historique bitemporel** : un instrument évolue (grille de pas, lot, nom, place, calendrier). Chaque changement est une nouvelle **version complète** (`InstrumentVersion`), jamais modifiée, qui porte deux dates : sa période de validité (temps valide) et l'instant où Njord l'a enregistrée (temps de connaissance). Une correction est une version enregistrée plus tard sur la même période. `InstrumentHistory` regroupe les versions d'un instrument, en ajout seul ; pour un `PointInTime` (instant décrit, instant de connaissance), la version retenue est la dernière enregistrée parmi celles connues alors et valides à l'instant décrit. À tout instant de connaissance, les versions connues couvrent une seule période, sans trou : chaque instant de cette période a exactement une version. `ReferenceHistory` donne les instruments à un `PointInTime`, pour construire l'univers d'un jour de backtest avec les caractéristiques de ce jour, soit avec la connaissance actuelle, soit telles qu'on les connaissait au premier lancement (reproductibilité, `NF-10`, `BT-08`). Plus tard : historisation bitemporelle des liens d'identifiants (aujourd'hui en temps valide seul) et stockage dans `Njord.Reference`.
  - Caractéristiques par classe d'actifs (`InstrumentTerms`) : actions, indices, futures, options, FX (comptant et terme standard), obligations (coupon fixe, variable ou zéro, remboursement in fine), repos, swaps (IRS, OIS, base, devises) et swaptions européennes. Dates contractuelles en `DateOnly`. Conventions de taux : `Tenor`, `RateIndex`, décompte des jours, ajustement des jours ouvrés, fréquence.
  - **Opérations sur titres** (`CorporateAction`) : split et regroupement, dividende en espèces, dividende en actions, spin-off (actions d'un nouvel instrument reçues) et droits préférentiels (un droit négociable par action, souscription à prix décoté). Une OST prend effet à l'ouverture de son ex-date. En backtest, on négocie les prix bruts : les droits en titres (`ShareEntitlement`) modifient la position à l'ex-date, au moment où le prix baisse, pour que le P&L reste continu ; les espèces (`CashEntitlement`) sont créditées à la date de paiement ; une position courte doit le dividende. Pour la recherche, `PriceAdjustmentSchedule` ajuste les séries en arrière par facteurs multiplicatifs (la dernière valeur reste réelle) : vue brute, vue ajustée des changements de capital (split, dividende en actions, droits au prix théorique ex-droit, spin-off), vue de rendement total (avec les dividendes en espèces). Les volumes et tailles suivent le nombre d'actions (× 4 avant un split 4:1) : splits et dividendes en actions seulement. `RelativeTo` choisit un autre jour de référence. Une OST dont le facteur ne peut être calculé faute de prix est écartée et signalée. Les OST sont bitemporelles comme les instruments : `CorporateActionHistory` est en ajout seul, et une correction (même type, même instrument, même ex-date, enregistrée plus tard) ne prévaut qu'à partir de son enregistrement. Plus tard : rompus payés en espèces, fusions et offres, ajustement des options (quotité, prix d'exercice), retenues à la source.
  - **Chaînes de futures et rolls** : `FutureChain` regroupe les contrats d'un produit (code produit des `FutureTerms`) par date de dernière négociation ; un `MonthCycle` (codes F à Z, par exemple `HMUZ`) restreint les échéances parcourues. La règle de roll est choisie par la stratégie (`IRollRule`, point d'extension) : `DaysBeforeExpiryRoll` (N jours de cotation avant la dernière date de négociation, comptés avec le calendrier du produit, sans market data) ou `ActivityCrossoverRoll` (le jour de cotation suivant celui où l'échéance suivante dépasse la courante en volume ou en open interest, observé à la clôture pour n'utiliser aucune donnée future, avec une date limite avant l'échéance). `RollSchedule` donne le contrat détenu chaque jour. Pour la recherche, `ContinuousContract` construit une série continue brute, ajustée par différence (« Panama » : préserve les écarts en points, peut devenir négative) ou par ratio (préserve les rendements) ; un roll sans prix est écarté et signalé.
  - **Chaînes d'options** : `OptionChain` regroupe les options d'un sous-jacent par échéance, prix d'exercice et call/put ; elle donne les prix d'exercice d'une échéance, la série la plus proche d'un prix de référence (à la monnaie) et la première échéance après une date. Base des surfaces de volatilité (`PRC-04`).
  - **Deux niveaux pour l'OTC** : les produits standards cotés (swap 10 ans, repo O/N, swaption 1Y10Y) sont des instruments ; un contrat négocié (dates, nominal, taux, décote) relèvera du domaine du trading. Plus tard : swaps d'inflation, swaptions bermudéennes, obligations amortissables, remboursables ou indexées.
  - **Grilles de pas de cotation** : une `TickTable` découpe l'axe des prix en tranches (`TickBand` : seuil inclus, pas), par exemple une grille MiFID II. Un pas constant est une grille d'une seule tranche, qui s'applique à tous les prix, négatifs compris ; une grille à plusieurs tranches commence à 0, et un prix négatif y est hors grille. Chaque seuil est un multiple des pas des deux tranches voisines, ce qui garantit qu'un décalage d'un pas tombe toujours sur la grille. Pour le hot path, `TickTableSet` range toutes les tranches de la session bout à bout dans deux tableaux (seuils, pas) ; une grille partagée par de nombreux instruments y est stockée une fois, et la spec ne garde qu'un `TickTableId`. Opérations sans allocation ni exception, par parcours linéaire des tranches : pas applicable, prix sur la grille, arrondi vers le bas ou le haut, décalage de *n* pas en franchissant les seuils. Le changement de grille d'une action (tranche de liquidité recalculée) prend effet à la session suivante ; son historisation datée relèvera de `Njord.Reference`.
  - **Projection compacte pour le hot path** : `InstrumentSpec` (`readonly record struct` de 72 octets, sans référence) reprend tous les champs de taille fixe utiles au trading (identité, place, devise, classe d'actifs, cotation, `TickTableId`, `TradingCalendarId`, pas de quantité, `Multiplier`, fin de négociation, sous-jacent, prix d'exercice, call/put, style, devises FX) ; les champs sans objet restent vides. `Multiplier` est le multiplicateur en virgule fixe à 10⁻⁶, converti exactement depuis le `decimal` ; `Exposure` = prix × quantité × multiplicateur, exacte sur 128 bits à l'échelle 10⁻²¹, comparée aux limites de risque converties à l'avance.
  - **Calendriers de cotation** : un `TradingCalendar` (code, fuseau IANA) décrit les séances habituelles de chaque jour de la semaine (`WeeklySchedule`, `DaySchedule`, `TradingSession` en heure locale, éventuellement ouverte la veille, comme les futures de 17 h à 16 h) et une **liste datée** de journées spéciales (`SpecialDay` : jour férié, clôture anticipée, séance exceptionnelle), fournie par le référentiel. Le calendrier est porté par les `TradingRules`, car les horaires varient par produit sur une même place ; `null` signifie une négociation continue (crypto, OTC). Les conversions en UTC passent par `TimeZoneInfo` (base IANA du système, identique sous Windows et Linux) ; une heure locale sautée ou répétée par un changement d'heure est lue avec le décalage standard, pour qu'une conversion n'échoue jamais. Pour le hot path, les séances des jours de la session (le jour en live, la période en backtest) sont compilées en fenêtres UTC dans un `TradingSessionSet`, chaque calendrier distinct une seule fois : « marché ouvert ? » est une recherche dichotomique sans allocation, et hors des jours compilés le marché est fermé. La fin de négociation d'un dérivé est la clôture réelle de son dernier jour de négociation, reculée au jour ouvré précédent quand la date tombe un jour férié. Plus tard : génération des fériés par règles (Pâques, n-ième jour de semaine), calendriers de règlement pour l'ajustement des dates d'obligations et de swaps, et historisation des changements d'horaires.
- **Courbes de taux** (`RateCurve`, DATA-11) : les taux d'une devise un jour donné, par maturité en années (`CurveTime` : un anniversaire est un nombre entier) : taux zéro-coupon, facteur d'actualisation, taux forward, toujours en **composition continue** et en fraction (0,0325 pour 3,25 %). Deux formes, selon la publication : `SvenssonCurve` (les six paramètres de la Fed et de la BCE, en % comme publiés ; toute maturité est calculée sans interpolation ; avant 1980 la Fed n'a qu'une bosse, `NelsonSiegel`) et `ParYieldCurve` (taux au pair du Trésor américain, coupons semestriels : un bon jusqu'à six mois paie en une fois, puis les facteurs d'actualisation sont déduits de proche en proche). Au-delà de la dernière maturité publiée, la courbe refuse de répondre ; avant la première, elle répond d'après sa forme. Ces courbes sont celles d'emprunts d'État ; la construction depuis des instruments (PRC-03, swaps SOFR et €STR) viendra dans `Njord.Pricing`.
- **Trading** : ordres, exécutions, positions, et les **événements** correspondants.
  - **Ordre** : `OrderRequest` porte les termes (marché, limite, stop, stop-limite ; validité jour, jusqu'à annulation, IOC, FOK), `OrderEvent` un fait (envoyé, refusé, accepté, déclenché, exécuté, modifié, annulé, expiré), et `Order` l'état obtenu en appliquant les faits l'un après l'autre (`ADR-015`). Ce sont des structures sans référence, pour le hot path et le journal. Un fait impossible (exécuter un ordre annulé) est un bug et lève une exception ; un ordre mal formé est refusé, avec sa raison.
  - **Validité jour** : jusqu'à la clôture du jour de négociation en cours, ou du suivant si le marché est fermé ; une pause entre deux séances ne termine rien. `TradingSessionSet` garde pour cela les clôtures de jour, à part des séances, car deux jours qui se touchent (change) n'y font qu'une séance. Aucun ordre ne survit à son instrument.
- **Ports transverses** : `IClock`.

### 6.2 Modules métier

| Module | Responsabilité | Ports principaux (exemples) | Exigences |
|---|---|---|---|
| `Njord.Data` | Ingestion, cache, stockage et rejeu de market data ; qualité ; agrégation | `IHistoricalDataProvider`, `IMarketDataFeed`, `IMarketDataStore`, `IMarketDataCache`, `IStorageBackend`, `IRateCurveStore`, `IRateCurveProvider` | DATA-01…14 |
| `Njord.Reference` | Référentiel d'instruments, attribution des `InstrumentId`, liens datés avec les identifiants externes (un identifiant désigne au plus un instrument à une date donnée), résolution à une date, OST, rolls, calendriers. Aujourd'hui : symboles Njord et codes des fournisseurs (`InstrumentReference`), splits et dividendes (`CorporateActionUpdate`), règles de marché (`InstrumentDefinitionReader`), voir §7.2. | `IReferenceDataStore`, `IReferenceDataProvider`, `ICorporateActionStore`, `ICorporateActionProvider`, `IInstrumentResolver` | DATA-09, DATA-10 |
| `Njord.Analytics` | Indicateurs et statistiques, partagés par les graphiques et les stratégies | — (bibliothèque pure) | ANA-02, ANA-04 |
| `Njord.Pricing` | Modèles de pricing, grecs, courbes, surfaces, calibration | `IPricingModel`, `ICurveBuilder`, `IVolSurfaceBuilder` | PRC-01…06 |
| `Njord.Strategies` | API de stratégie, versionnement, bibliothèque de briques communes. Ne compile rien : la compilation est un adaptateur (`Njord.Scripting`) | `Strategy` (classe de base), `StrategyLibrary`, `IStrategyContext`, `IStrategyCompiler`, `IStrategyFiles` | STRAT-02, 03, 06, 07 |
| `Njord.Engine` | Pipeline Disruptor, modes live et replay, handlers ; univers négociable de la session (`TradableUniverse`, `InstrumentSpecTable`) | `IEventHandler<T>` | NF-01, STRAT-02 |
| `Njord.Backtest` | Préparation d'un backtest, flux de rejeu, résultats, moteur vectorisé, rapports | — | BT-01…09 |
| `Njord.Optimization` | Recherche de paramètres, walk-forward, validation, allocation de portefeuille, répartition sur workers | `IOptimizer`, `IObjective` | OPT-01…05 |
| `Njord.Execution` | OMS, ordres et états, routage, venue simulée avec ses modèles de remplissage et de coûts (partagés par le backtest et le trading simulé), rapprochement | `IExecutionVenue`, `IOrderRouter`, `IFillModel`, `ICostModel` | TRD-01…09 |
| `Njord.Portfolio` | Positions, liquidités par devise, P&L | — | BT-06, RSK-02 |
| `Njord.Risk` | Contrôles pré-trade, expositions, VaR, stress | `IPreTradeCheck` | RSK-01…06 |
| `Njord.Monitoring` | Métriques, latences, santé, alertes | `IAlertRule`, `INotifier` | MON-01…05 |
| `Njord.Security` | **Points d'insertion uniquement** : implémentations par défaut sans effet | `ISecretProvider`, `IAccessPolicy`, `IAuditLog` | NF-08 |

**Univers négociable de la session.** Au démarrage d'une session, hors du hot path, `Njord.Engine` compile chaque `Instrument` en `InstrumentSpec`. Un instrument non compilable (sans règles de négociation, multiplicateur non représentable, identifiant en double) n'a pas de spec : il est écarté avec une raison explicite, signalée à l'utilisateur dans l'interface pour qu'il corrige le référentiel, et la session continue sur l'univers négociable. La table des specs est immuable pendant la session : un tableau indexé par `InstrumentId` donne la position dans un tableau dense de specs (deux lectures, sans hachage ni allocation) ; ces positions servent aussi aux autres états par instrument du pipeline. Les grilles de pas des instruments retenus sont rassemblées dans le `TickTableSet` de la session, et leurs calendriers dans son `TradingSessionSet`, chacun une seule fois. Un instrument est négociable à un instant s'il n'est ni échu ni radié et si son marché est en séance. Un ordre sur un instrument absent de la table est rejeté avec une raison explicite, sans interrompre le pipeline.

### 6.3 Couches et règles de dépendance

Objectif : **aucune dépendance croisée entre le métier et la technique**. Le métier ne référence jamais un projet technique, de présentation ou un host. Le graphe complet des références de projet est dans [diagrams/architecture-logicielle.dot](diagrams/architecture-logicielle.dot).

| Couche | Projets | Peut référencer |
|---|---|---|
| **Noyau** | `Njord.Domain` | rien |
| **Métier** | `Data`, `Reference`, `Analytics`, `Pricing`, `Strategies`, `Engine`, `Backtest`, `Optimization`, `Execution`, `Portfolio`, `Risk`, `Monitoring`, `Security` | Noyau, `Njord.Composition`, autres modules métier (ports uniquement) |
| **Contrats d'application** | `Njord.Serialization`, `Njord.Contracts`, `Njord.Plugins.Abstractions`, `Njord.Composition` | Noyau, autres contrats d'application |
| **Technique** | `Njord.Bus`, `Njord.Storage`, `Njord.Platform`, `Njord.Plugins`, `Njord.Scripting`, `Njord.Connector.*` | Noyau, contrats, ports du métier, autres projets techniques |
| **Présentation** | `Njord.Ui.Core`, `Njord.Ui.Controls`, `Njord.Plugin.*` | Noyau, contrats, technique, bibliothèques métier pures (`Analytics`) |
| **Hosts** | `Njord.App`, `Njord.Host`, `Njord.Live`, `Njord.Worker` | tout, pour composer ; jamais référencés |
| **Outils de build** (`src/Build`) | `Njord.Serialization.Generators` | rien ; référencés uniquement comme analyseurs (exécutés à la compilation, jamais livrés) |

Références entre modules métier (graphe acyclique) :

| Module | Référence |
|---|---|
| `Optimization` | `Backtest` |
| `Backtest` | `Engine`, `Data` |
| `Engine` | `Strategies`, `Risk`, `Execution`, `Portfolio`, `Data` |
| `Strategies` | `Analytics` |
| `Risk` | `Pricing`, `Portfolio` |
| `Portfolio` | `Execution` |
| `Data` | `Reference` |
| `Analytics`, `Pricing`, `Reference`, `Execution`, `Monitoring`, `Security` | Noyau uniquement |

Règles :

- Un module métier dépend du domaine et, si nécessaire, des **ports** d'autres modules, jamais de leurs implémentations.
- Les adaptateurs techniques implémentent les ports : `Storage` → `IMarketDataStore`, `IReferenceDataStore`, `IEventJournal` ; `Scripting` → `IStrategyCompiler` ; connecteurs → fournisseurs de données et venues.
- Plugins et connecteurs sont **chargés dynamiquement** : aucun host ne les référence à la compilation.
- La présentation ne parle au métier que par le bus (`Contracts`), à l'exception des bibliothèques pures sans état (`Analytics`, pour les indicateurs incrémentaux).
- Seul l'assemblage au démarrage (composition root de chaque processus) connaît les implémentations concrètes.
- **Composition (`ADR-023`, décision du 21/12/2026).** Chaque projet enregistre ses propres services dans une classe d'extension, `<Projet>ServiceCollectionExtensions` (par exemple `AddMarketDataHistory`, `AddParquetMarketDataStore`), et lit lui-même sa section de configuration. Le host ne fait qu'appeler ces extensions dans sa classe `*Composition`. Seules ces classes touchent au conteneur ; aucun autre code ne reçoit `IServiceProvider`, ne résout un service ni n'en crée par le conteneur. Plusieurs services d'un même port se distinguent par une clé (`IKeyedService<TKey>`) et ne s'injectent jamais en liste : le consommateur reçoit une `IServiceFactory<TKey, TService>` (`Njord.Composition`), qui donne le service d'une clé. Le conteneur est validé à sa construction, dans tous les environnements : un service manquant arrête le processus au démarrage.
- **Paquets par couche.** Le domaine n'en référence aucun. Les modules métier ne référencent que `Microsoft.Extensions.DependencyInjection.Abstractions` et `Microsoft.Extensions.Options.ConfigurationExtensions`, pour s'enregistrer ; `Njord.Composition` les seules abstractions du conteneur ; `Njord.Plugins.Abstractions` celles du conteneur et de la configuration. Les autres contrats d'application n'en référencent aucun.
- Ces règles sont vérifiées par des tests d'architecture automatisés (`Njord.Architecture.Tests`).

---

## 7. Persistance

### 7.1 Market data

| Aspect | Décision |
|---|---|
| Objectif | Constituer un **historique local** : rien de ce qui a été téléchargé n'est redemandé (`DATA-04`). C'est la copie locale permanente des données des fournisseurs, sans purge (`DATA-07`). |
| Port | `IMarketDataStore`, en termes métier seulement (séries, jours, lots d'événements, couverture), sans fichier ni chemin. Les fichiers en sont une implémentation ; une **base de données** en sera une autre, sans toucher au reste de l'application (chantier ultérieur, base non choisie). Une **suite de tests de contrat** vérifie toute implémentation, et un **outil de migration** copie un store dans un autre en passant par le port. |
| Séries | Une série = un instrument, un type de donnée (transactions, meilleure offre et demande, barres d'une période) et **un fournisseur** : deux sources ne sont jamais mélangées. Chaque jour enregistré garde sa **provenance** (fournisseur, jeu de données, date du téléchargement, version du connecteur), dans le fichier (sa date de téléchargement aussi dans le nom du fichier). |
| Couverture | Au **jour UTC** (le même pour toutes les places, indépendant des calendriers) : on télécharge et on enregistre par jour entier, en regroupant les jours manquants consécutifs en un seul appel. Un jour sans données est noté couvert et vide, pour ne jamais le redemander. Un jour qui a commencé mais n'est pas réglé (sa fin plus le délai de règlement du fournisseur n'est pas passée) est enregistré **incomplet** : il est retéléchargé en entier à chaque demande et remplacé, sans garder de version, jusqu'à ce qu'il soit réglé. Un jour pas encore commencé n'est ni téléchargé ni rendu. Deux demandes simultanées d'une même série ne téléchargent qu'une fois. |
| Versions et corrections | Un jour complet ne change plus. Ses corrections ne sont demandées au fournisseur que sur demande explicite (`RefreshAsync`, chaque appel coûte) ; un jour dont les données ont changé reçoit une **nouvelle version**, l'ancienne est gardée. Chaque version est datée par l'instant où Njord l'a connue (date de téléchargement de sa provenance) : la lecture courante rend la dernière version, la lecture **as of** un instant rend ce qui était connu alors, sans rien télécharger (refaire un backtest à l'identique). |
| Service | `HistoricalDataService` (`Njord.Data`) : seule entrée du reste de l'application. Les échecs attendus (pas de fournisseur pour la source, fournisseur en échec, jour inconnu à la date demandée) sont des résultats explicites qui nomment les jours manquants ; les jours déjà téléchargés restent acquis. |
| Chargement par le bus | Les autres processus demandent un chargement au Host par la commande `LoadHistory`, l'instrument étant nommé par son symbole Njord à une date (aujourd'hui par défaut) ; l'historique remonte sous ses anciens symboles. Le Host acquitte aussitôt, puis publie les noms successifs de l'instrument et leurs jours de raccord, un événement par jour prêt et un événement de fin (`HistoryLoadService`, détail : [04-protocole-bus.md](04-protocole-bus.md) §11). Les données ne passent pas par le bus : chaque processus lit les fichiers lui-même, environ 50 fois plus vite qu'un flux d'événements, et sans charger le Host (décision du 21/12/2026). Des consommateurs sur d'autres machines liraient par une implémentation distante de `IMarketDataStore` (Arrow Flight, par exemple), sans changement pour eux. |
| Lecture ajustée | `AdjustedHistoryReader` (`Njord.Data`) lit une période brute, ajustée des changements de capital, ou dividendes compris (`PriceAdjustment`), prix et volumes ; les fichiers et le cache gardent toujours les données brutes, que négocie un backtest. **Jour de référence** : par défaut celui du dernier prix lu, qui reste réel ; un split postérieur ne change donc pas le résultat. Le facteur d'un dividende vient du dernier prix de la série avant l'ex-date (séance étendue comprise), cherché à travers les jours vides mais jamais au-delà d'un jour absent du dossier : l'OST est alors écartée et signalée. Une OST prend effet à minuit, **heure du marché**, alors que les fichiers sont coupés en UTC : le fuseau de chaque pays se règle dans `Njord:Data:MarketTimeZones` (`US` : `America/New_York`), et un pays absent arrête la lecture ajustée. Le résultat dit quand la source a été interrogée pour la dernière fois sur les OST. Une lecture « telle que connue à » une date n'applique que les OST enregistrées à cette date. |
| Migration | `Njord.Host migrate-history --to <dossier>` copie tout l'historique du dossier de données configuré vers un autre dossier, toutes versions et provenances comprises, puis s'arrête sans démarrer le Host (`HistoryMigration`, `Njord.Data`, par le port, d'un store à l'autre). L'origine n'est que lue. Une version déjà présente dans la cible est sautée : relancer la commande reprend une copie interrompue ou rattrape ce que le Host a écrit entre-temps. Une version plus ancienne que celle de la cible est laissée de côté et signalée (code de sortie 1). On change ensuite `Njord:Data:Folder` soi-même (décision du 21/12/2026). |
| Format | **Parquet** (`ADR-006`) : auto-descriptif, lisible depuis tout langage (Python, R, Java, Rust, DuckDB…), colonnes lues par leur nom. Le schéma de fichier est documenté et versionné, distinct des classes C# : on n'ajoute que des colonnes, sans jamais renommer ni changer un type ; à la lecture, une colonne absente prend sa valeur par défaut, une colonne inconnue est ignorée. Prix en `DECIMAL(18,9)`, quantités en `DECIMAL(18,6)` sur `INT64`, horodatages en `TIMESTAMP(NANOS, UTC)`. Bibliothèque **ParquetSharp**, horodatages en `DELTA_BINARY_PACKED`, compression Snappy, groupes de 128 000 lignes, choisis sur mesure. Schéma et mesures : [05-format-market-data.md](05-format-market-data.md). |
| Organisation | Un fichier par version d'un jour d'une série, `marketdata/<type>/<fournisseur>/<instrument>/<année>/<jour>.v<connue depuis>.<complétude>.<événements>.parquet` : le nom décrit la version, si bien que lister le dossier d'une série donne sa couverture, sans fichier catalogue à tenir à jour. Écriture dans un fichier temporaire renommé ensuite : un arrêt brutal ne laisse rien de partiel. Le Host est le seul à écrire ; les autres processus lisent directement les fichiers. Implémentation : `Njord.Storage` (`ParquetMarketDataStore` sur un `IStorageBackend`, disque local au départ). Détail : [05-format-market-data.md](05-format-market-data.md) §7. |
| Cache mémoire | Optionnel et distinct de l'historique : `IMarketDataCache`, placé devant la lecture. Seule l'implémentation sans cache existe ; un cache en mémoire borné, ou partagé (Redis…), viendra si une mesure le justifie. Le flux de lecture marche à l'identique sans lui. |
| Volumétrie | Un seul disque local en J1. Le stockage passe par `IStorageBackend` : ajouter des volumes, un NAS ou un stockage distant revient à ajouter une implémentation (`DATA-08`). |
| Fournisseurs | `IHistoricalDataProvider`, un connecteur par fournisseur. Le code d'un instrument chez un fournisseur (ticker) vient du port `IProviderCodes` de `Njord.Data`, daté, servi par le référentiel (`ReferenceProviderCodes` : l'identifiant du schéma de la source, §7.2). Clé d'API hors du dépôt, lue par `ISecretProvider` (`Njord.Security`, `NF-08`) ; pour commencer, un fichier JSON de l'utilisateur (`FileSecretProvider`, `Njord.Platform`), plus tard des variables d'environnement alimentées par le déploiement. |
| Massive (ex-Polygon) | Premier connecteur, `Njord.Connector.Massive`, API REST (`https://api.massive.com`). Ses fournisseurs partagent une connexion (`MassiveConnection`) : un seul rythme d'appels pour l'abonnement, la clé dans un en-tête. **Référentiel** (`MassiveReferenceDataProvider`) : actions et ETF américains avec l'historique de leurs tickers (`v3/reference/tickers/{ticker}`, puis `vX/reference/tickers/{id}/events`, expérimental : en cas d'échec, ou si l'historique contredit le ticker actuel — il donne `BRK` pour `BRK.B` —, le ticker actuel seul depuis la date de cotation, avec un avertissement) et leur FIGI composite ; indices (`I:SPX`) et paires de change (`C:EURUSD`) ; futures (`futures/v1/contracts`, `ESZ6` ↔ `FUT:ES.2026-12` ; le ticker Massive revient tous les dix ans, il ne vaut donc que du premier au dernier jour de négociation ; Massive garde une ligne par contrat et par jour, Njord ne lit que la dernière, et une famille ne contient que les contrats cotés le jour de l'import : un contrat échu s'importe par son symbole) ; options (`v3/reference/options/contracts`, `O:SPXW261218C06000000` ↔ `OPT:SPXW.2026-12-18.C.6000` ; une famille d'options d'indice est demandée sur son indice, `SPXW` sur `SPX`, sans le préfixe `I:` ; la quatrième lettre du code CFI, `I`, distingue une option d'indice d'une option sur action ; l'indice de chaque racine se règle dans la configuration, `Njord:Plugins:massive:IndexOptionRoots`, et une racine absente est prise pour le code de l'indice). Chaque classe dépend de son abonnement Massive (Stocks, Indices, Currencies, Futures, Options). Ces formats, absents de la documentation, ont été confirmés par un essai réel le 22/12/2026. **Splits et dividendes** (`MassiveCorporateActionProvider`) : `stocks/v1/splits` et `stocks/v1/dividends`, demandés sous chaque ticker de l'instrument, pour les jours où il le portait (deux appels par ticker) ; les dividendes d'un même ex-date sont additionnés ; ceux d'une autre devise que le dollar sont écartés et signalés. L'essai du 22/12/2026 les a obtenus depuis 2003, au-delà des 2 ans annoncés. Massive ne donne ni spin-off ni droits préférentiels. Les opérations d'avant un changement de nom se retrouvent sous l'ancien ticker (confirmé avec `FB` et `MMC`). **Données de marché** (`MassiveHistoricalDataProvider`), à des adresses propres à chaque classe, que le référentiel donne avec le code (`ProviderCode`) : actions, ETF et options, transactions (`v3/trades`), cotations (`v3/quotes`) et barres (`v2/aggs`) ; change, cotations (sans taille, donnée à zéro) et barres ; indices, barres seules (sans volume, donné à zéro) ; futures, transactions, cotations et barres sous `futures/v1/`. Ce que Massive n'a pas est refusé sans appel. Selon l'abonnement : le gratuit (Basic) ne donne que les barres d'une minute et plus, 2 ans, 5 appels par minute, et parmi les indices `I:NDX` mais pas `I:SPX` (essai réel du 22/12/2026). Transactions, cotations et barres d'une seconde, refusées par cet abonnement, ne sont vérifiées que d'après la documentation. **Heure de l'événement = heure de diffusion consolidée** (`sip_timestamp`), qui est aussi l'heure de réception et l'ordre du fournisseur (décision du 21/12/2026). Une suite de jours de même ticker est demandée en une requête, page après page ; les appels sont espacés selon la limite de l'abonnement. Clé dans un en-tête, jamais dans une adresse ; une page suivante sur un autre serveur est refusée. Barres non ajustées (les ajustements sont ceux de Njord, d'après les OST) ; pas de barres journalières, que Massive coupe sur le jour new-yorkais et non sur le jour UTC. Un côté vide d'une cotation, donné à zéro, devient indéfini. |

### 7.2 Autres données : fichiers maison

Aucune base de données (`ADR-007`). Le store de market data est conçu pour pouvoir migrer vers une base plus tard (§7.1).

| Donnée | Format |
|---|---|
| Configuration, workspaces, dashboards, paramètres de stratégie | JSON (`System.Text.Json`), lisible et éditable à la main |
| Référentiel d'instruments | JSON par classe d'actifs, chargé et indexé en mémoire |
| Code des stratégies et versions | Fichiers sources `.cs`, un dossier par stratégie et un dossier commun ; version identifiée par l'empreinte du code, enregistrée à côté des valeurs des paramètres (`STRAT-07`) |
| Résultats de backtest et d'optimisation | Dossier par exécution : manifeste JSON, séries de résultats en format colonnaire, journal d'événements |
| Ordres, exécutions, actions (live et simulé) | **Journal d'événements binaire, en ajout seul** (§8) |

**Référentiel d'instruments (première étape, DATA-09).** `InstrumentReference` (`Njord.Reference`) tient, pour chaque instrument, son `InstrumentId`, son nom et ses identifiants datés : ses symboles Njord (§6.1) et ses codes chez chaque fournisseur, un schéma par source.

- **Fichiers** : un par classe de symbole dans `reference/` (`index.json`, `equity.json`, `etf.json`, `fx.json`, `future.json`, `option.json`), indentés, triés, dates en `yyyy-MM-dd` (le jour `until` n'est plus couvert), pour se lire, se corriger à la main et se comparer. Chaque fichier est remplacé atomiquement ; un fichier vide est supprimé. Implémentation : `JsonReferenceDataStore` (`Njord.Storage`), derrière le port `IReferenceDataStore`.
- **Règles** : un symbole, ou un code d'un schéma, désigne au plus un instrument à une date ; un instrument a au plus une valeur par schéma à une date, et au moins un symbole Njord. Un fichier qui les enfreint arrête la lecture avec un message qui nomme l'instrument. Les `InstrumentId` sont attribués dans l'ordre, jamais réutilisés.
- **Usage** : les stratégies, les commandes et les données stockées nomment les instruments par leur symbole strict (`ResolveAsync`, à une date) ; la recherche, pour les écrans, trouve aussi par n'importe quel code et par le nom (`SearchAsync`) et répond par les symboles Njord. Changer de ticker ajoute un identifiant daté (`AddIdentifierAsync`) et termine l'ancien le même jour.
- **Import** (`InstrumentImport`, DATA-10) : un symbole, ou une famille entière, est décrit par un fournisseur (`IReferenceDataProvider`, un par source, par `IServiceFactory`) puis fusionné en une fois et enregistré une fois : une description dont aucun identifiant n'est pris devient un instrument ; une description dont les identifiants désignent un seul instrument le complète des schémas qui lui manquent (une fiche saisie à la main reçoit son code fournisseur, sans perdre son identité ni son nom) ; une description qui en désigne plusieurs est refusée, avec la raison. Commande : `Njord.Host import-instruments [--source MASSIVE] EQ:AAPL.US FUT:ES OPT:SPXW` (le Host ne démarre pas ; code de sortie 1 si une demande échoue ou si un instrument est refusé).
- **Par le bus** (`InstrumentReferenceService`, [04-protocole-bus.md](04-protocole-bus.md) §12) : les autres processus résolvent un symbole, cherchent et importent par le Host, seul écrivain du référentiel.
- **Opérations sur titres** (DATA-10) : `CorporateActionUpdate` demande à un fournisseur (`ICorporateActionProvider`, un par source) les splits et dividendes d'une action ou d'un ETF, ajoute ceux qui manquent, enregistre les corrections, et retire une annonce que la source ne donne plus ; une OST passée n'est jamais effacée, même si l'abonnement ne remonte plus jusqu'à elle. Un chargement d'historique le fait avant de télécharger, sauf si la source a répondu depuis moins d'un jour ; un échec est annoncé et n'empêche pas le chargement. L'utilisateur le demande par le bus ou par `Njord.Host update-corporate-actions [--source MASSIVE] EQ:AAPL.US ETF:SPY.US`, et la source est alors toujours interrogée. Même traitement dans tous les cas.
- **Fichiers des OST** : un par instrument, `reference/corporate-actions/<InstrumentId>.json`, derrière le port `ICorporateActionStore`. Un spin-off ou une émission de droits s'y ajoute à la main ; sans `origin`, une OST est `MANUAL` et aucune mise à jour n'y touche. Exemple : `{ "kind": "split", "exDate": "2020-08-31", "received": 4, "held": 1 }`.
- **Courbes de taux** (DATA-11) : `RateCurveReader` (`Njord.Data`) donne l'historique d'une courbe, nommée devise, nature, source : `EUR.ALL.ECB` (tous les États de la zone euro), `EUR.AAA.ECB`, `USD.GOV.FED`, `USD.PAR.TREASURY`. Un modèle ne demande que la devise : la courbe par défaut se règle dans `Njord:Data:DefaultRateCurves` (décision du 22/12/2026 : tous les États pour l'euro). L'historique est chargé une fois, puis lu sans accès disque ; un jour sans courbe prend la dernière publiée, au plus 14 jours avant (week-ends, jours fériés, publication hebdomadaire de la Fed), et la réponse dit de quel jour elle est. Une courbe révisée par sa source reçoit une nouvelle version, l'ancienne est gardée : la lecture **as of** rend les taux connus alors. La courbe d'un jour paraît après sa clôture, souvent le lendemain : un backtest qui ne doit rien savoir d'avance demande celle de la veille.
- **Fichiers des courbes** : un par courbe, `rates/<courbe>.json`, derrière le port `IRateCurveStore`, avec les chiffres exacts de la source (paramètres de Svensson ou taux au pair, en %).
- **Sources des courbes** : port `IRateCurveProvider`, un par courbe, choisi par son nom ; plugin `Njord.Connector.OfficialRates`, gratuit, sans clé ni réglage. **Fed** (`feds200628.csv`) : tout l'historique depuis 1961 en un fichier, remplacé chaque semaine, donc relu en entier, ce qui révèle les révisions ; notes et obligations seulement, donc moins fiable sous un an. **Trésor américain** : un fichier par année depuis 1990, bons compris ; au Nouvel An, le fichier de l'année n'existe pas encore. **BCE** (`data-api.ecb.europa.eu`, jeu `YC`) : paramètres depuis septembre 2004, demandés à partir d'un jour ; service lent (10 à 60 s mesurées) et parfois en erreur passagère. Un jour publié sans aucun taux est sauté. Conditions d'usage : domaine public pour la Fed ; réutilisation libre pour la BCE en citant la source, et un produit payant doit dire que ces données sont gratuites sur son site.
- **Mise à jour des courbes** : `RateCurveUpdate` (`Njord.Data`) ajoute les jours manquants et garde les révisions. La première fois, tout l'historique est téléchargé, par la commande `Njord.Host update-rate-curves [--whole-history] [EUR.ALL.ECB …]` (sans nom : toutes les courbes ; le Host ne démarre pas ; code de sortie 1 si une courbe échoue, 2 si le nom est inconnu). Ensuite, les 30 jours avant le dernier enregistré sont redemandés avec les nouveaux, pour voir les révisions récentes ; `--whole-history` redemande tout. `RateCurveUpdateService` tient à jour **les seules courbes déjà chargées** : au démarrage du Host, puis toutes les heures, celles dont la source a répondu il y a plus d'un jour ; une source en panne est donc réinterrogée une heure plus tard.
- **Règles de marché** : `InstrumentDefinitionReader` donne la fiche complète d'un instrument (`Instrument`, §6.1), telle qu'un moteur en a besoin pour négocier : identité du référentiel, termes lus dans le symbole, règles de la configuration `Njord:Reference` (décision du 23/12/2026). Une règle de `MarketRules` nomme les symboles qu'elle couvre (`EQ:*.US`, `FUT:ES.*`, `EQ:BRK-A.US`) et donne place, devise, pas par palier de prix, lot, multiplicateur, calendrier, et pour un dérivé règlement, exercice et sous-jacent. Si plusieurs règles couvrent un symbole, chaque réglage vient de la plus précise qui le donne : une exception n'écrit que ce qui change ; deux règles aussi précises sont une erreur. Un réglage absent refuse l'instrument, avec son nom : jamais de valeur devinée.
- **Règles livrées** : `market-rules.json`, à côté du Host, lu avant `appsettings.json`, qui peut donc changer un réglage : actions, ETF et options américaines, options SPX et VIX, principaux futures du groupe CME, change. Calendriers de 2010 à 2028. Limites : les règles d'aujourd'hui valent aussi pour le passé ; les demi-cents de la règle 612 de la SEC, les séances écourtées du CME et le dernier jour de négociation des options SPX et VIX du matin (la veille de l'échéance) ne sont pas décrits ; la place des actions américaines est `XNYS` pour toutes ; les options d'une classe hors SPY, QQQ et IWM ont un pas de 0,05 puis 0,10 USD, prudent pour celles cotées au cent.
- **Échéance d'un future** : le dernier jour de validité de son code chez le fournisseur ; inconnue, l'instrument est refusé.
- **Plus tard** : caractéristiques complètes des instruments et version bitemporelle des liens.

### 7.3 Arborescence des données

```text
<NjordData>/
├── config/            configuration, workspaces, dashboards
├── rates/             courbes de taux, un fichier par courbe
├── reference/         référentiel d'instruments, OST (corporate-actions/), calendriers
├── marketdata/        store de market data (un fichier par version d'un jour)
├── strategies/        sources des stratégies (ou le dossier `Njord:Data:StrategiesFolder`)
├── runs/              résultats de backtests et d'optimisations
├── journal/           journaux d'événements du Live
└── logs/              journaux applicatifs
```

---

## 8. Event sourcing des ordres et positions

`ADR-015`.

- Chaque fait est un événement immuable : ordre créé, envoyé, accusé, rejeté, modifié, annulé ; exécution ; action manuelle ; déclenchement d'un contrôle de risque ; changement d'état d'une stratégie.
- Le journal est un fichier binaire en **ajout seul**, segmenté, où chaque enregistrement porte une séquence, un horodatage et une somme de contrôle. Il est écrit par un consommateur de l'anneau, hors du chemin critique.
- **Positions, P&L et état des ordres sont des projections** du journal. Pour accélérer la reprise, un *snapshot* périodique évite de tout rejouer.
- **Reprise après crash** : Live recharge le dernier snapshot, rejoue la fin du journal, puis se rapproche du broker (`TRD-09`, `NF-09`).
- **Audit post-trade** (`RSK-04`) : le journal est la source unique ; les outils d'analyse le relisent.
- Le même format sert en backtest : un résultat de backtest contient son journal, analysable avec les mêmes outils que le live.
- `IAuditLog` (`Njord.Security`) s'appuie sur ce journal, ce qui en fait le point d'insertion de la sécurité et de la conformité futures.

---

## 9. Numérique et temps

### 9.1 Prix et quantités (`ADR-009`)

| Usage | Représentation |
|---|---|
| Market data, ordres, exécutions, positions | **Virgule fixe sur `long`, échelle globale fixe par type** : `Price` au 10⁻⁹ (plage ± 9,2 milliards), `Quantity` au 10⁻⁶ (plage ± 9 200 milliards). Une valeur se lit sans son instrument. Comparaisons exactes, arithmétique entière rapide, aucune allocation. |
| Pricing, indicateurs, statistiques, optimisation | `double` |
| Montants monétaires agrégés (P&L, cash) | Virgule fixe avec précision de la devise ; conversions de change explicites |

La conversion entre virgule fixe et `double` est faite à la frontière, par des méthodes explicites (jamais de conversion implicite).

- **Pas de cotation** : donnée de l'instrument (`TickTable`, grille de `TickSize` par tranche de prix), utilisée pour valider et arrondir un prix en arithmétique entière. Le nombre de ticks n'est qu'un index interne du carnet d'ordres.
- **Prix absent** (ordre au marché, côté vide du carnet) : sentinelle `Price.Undefined` (`long.MinValue`), pour des slots de taille fixe sur le hot path ; `Price?` reste permis ailleurs.
- **Notionnel** : prix × quantité calculé sur 128 bits (`Math.BigMul`), échelle 10⁻¹⁵ ; comparé sans division aux limites de risque précalculées. L'arrondi vers un montant en devise (`Money`) se fait hors du hot path.
- **Montants** (`Money`, hors hot path) : montant `decimal` exact et devise, sans arrondi jusqu'à l'appel explicite de `CurrencyTable.Round` (aux décimales de la devise, demi s'éloignant de zéro), pour que les cumuls de fractions de centime restent exacts. Additionner deux devises différentes est un bug (exception) : on convertit d'abord. Les décimales viennent de la table ISO 4217 intégrée (`CurrencyTable.Iso4217` : EUR 2, JPY 0, BHD 3…).
- **Cotation en sous-unité** : un instrument coté en pence a la devise `GBX` (de même `ZAC`, `ILA`) ; la table des devises sait que GBX vaut GBP / 100, sans décimale. Les montants sont convertis vers la devise de règlement (`ToSettlement`) avant l'arrondi et dans le P&L.
- **Conversion de devises** : `ExchangeRateTable` rassemble les taux d'un instant entre devises principales ; une paire sert dans les deux sens, et une paire sans taux passe par une devise pivot (en général USD). Une conversion impossible est signalée (`TryConvert`), jamais devinée.
- **Débordements** : arithmétique non vérifiée sur le hot path (jamais d'exception) ; les plages sont validées aux frontières (import, saisie).

### 9.2 Temps (`ADR-010`)

- **Aucun code métier n'appelle `DateTime.Now` ni `DateTime.UtcNow`.** Tout passe par `IClock`, injectée : réelle en live, simulée en replay.
- Horodatages internes : `Timestamp`, un entier 64 bits en **nanosecondes UTC**.
- Fuseaux horaires, sessions de cotation et jours fériés relèvent du référentiel (calendriers de cotation, §6.1) et ne servent qu'à l'affichage et aux règles de session ; le hot path ne voit que des fenêtres de séance déjà converties en `Timestamp` UTC.
- Chaque événement de market data porte deux horodatages : celui de la place (*exchange time*) et celui de réception (*receive time*). Le backtest peut ainsi simuler la latence de réception.

---

## 10. Stratégies

### 10.1 Compilation et chargement (`ADR-008`)

- Les sources C# sont compilées par **Roslyn** dans l'application (`STRAT-01`), via le projet technique **`Njord.Scripting`**, qui implémente le port `IStrategyCompiler` du métier (`ADR-022`). Le même projet fournit autocomplétion et diagnostics à l'éditeur, ainsi que la génération de code de l'éditeur visuel.
- L'assembly compilé est chargé dans un **`AssemblyLoadContext` déchargeable**, ce qui permet de le recharger sans redémarrer. Plusieurs versions peuvent coexister : une session garde la sienne (`ILoadedStrategies`).
- Le code ne reçoit que les références de .NET, de `Njord.Domain`, `Njord.Analytics` et `Njord.Strategies` ; la version de C# est fixée. L'horloge du système est cherchée par le sens des noms, pas par leur écriture. Ce n'est pas un bac à sable : du code non éprouvé se lance dans un Worker (§10.2).
- Les assemblies de référence sont ceux du processus : Njord ne peut pas être livré en un seul fichier exécutable.
- La stratégie ne voit de Njord que l'API de stratégie : elle hérite de `Strategy`, dont le contexte (`IStrategyContext`) donne données, ordres, positions, journal et horloge ; jamais les connecteurs. Le contrat est décrit dans [07-strategies.md](07-strategies.md).
- **Deux niveaux** (décision du 23/12/2026) : la classe de base `Strategy` pour la technique, l'assemblage de briques (signaux, filtres, taille, sorties) pour le métier.
- **Libertés** (décision du 23/12/2026) : fichiers, réseau et threads sont permis ; l'auteur répond alors de la reproductibilité. Seule l'horloge du système est interdite. Les ordres ne partent que pendant un événement, sur son thread (`StrategyRunner`, `TurnCheckedContext`), sinon leur ordre changerait d'une exécution à l'autre.
- **Indicateurs** (`Njord.Analytics`, `ANA-02`) : mis à jour barre après barre, en `double`, sans allocation et à un coût qui ne dépend pas de la longueur (sommes glissantes), les mêmes pour les graphiques et les stratégies. Une stratégie les suit par `Follow` : ils sont mis à jour avant elle, et recalés lors d'un changement de capital, car les prix restent bruts.
- **Bibliothèque** (`StrategyLibrary`, `STRAT-07`) : lit un dossier de stratégie et le dossier commun une seule fois, en calcule la version (`StrategyVersion`), puis compile exactement ce qui a été lu. Elle décide de ce qui compte dans une version ; les fichiers viennent du port `IStrategyFiles` (`Njord.Storage`). La commande `check-strategies` du Host vérifie les stratégies sans le démarrer.
- **Briques** (`Bricks`, `STRAT-06`) : `ComposedStrategy` décrit chaque instrument avec `StrategyBuilder` ; `BrickTrader` décide à la fin de chaque barre et envoie les ordres. Une brique déclare ce dont elle dépend, et n'est mise à jour qu'une fois par barre, après ses dépendances. Le stop et l'objectif sont de vrais ordres, que les briques recalent lors d'un split, car le moteur ne modifie jamais un ordre en attente.
- Le module ne connaît pas le moteur : `StrategyRunner` reçoit les événements, et `Njord.Engine` s'y branchera par un adaptateur (étape 14).

### 10.2 Mode d'exécution selon le contexte

| Contexte | Exécution | Raison |
|---|---|---|
| Live et trading simulé | **In-process** dans Live, sur le thread de l'étape stratégies | Latence minimale (`NF-01`) |
| Backtest unitaire | In-process dans un Worker | Rapidité, débogage simple |
| Optimisation massive | **Multi-process** : plusieurs Workers en parallèle, chacun avec plusieurs threads | Exploiter toute la machine (`OPT-04`), isoler les crashs |
| Stratégie non éprouvée | Worker dédié | Isolation : un crash n'affecte rien d'autre |

Dans Live, une exception levée par une stratégie est interceptée : la stratégie fautive est arrêtée et ses ordres sont gérés selon la politique de risque, sans arrêter le pipeline.

### 10.3 Éditeur visuel (J3, `ADR-021`)

Le graphe de briques est **traduit en code C# lisible**, puis compilé comme toute autre stratégie. Il n'existe qu'un seul chemin d'exécution, et l'utilisateur peut « éjecter » le code généré pour le modifier à la main. Les briques sont celles de la bibliothèque commune (`STRAT-06`).

### 10.4 Python (J2, `ADR-019`)

- Processus Python **séparé** qui utilise un client du bus maison (paquet Python livré avec Njord).
- Il interroge le référentiel, lit directement les fichiers du store de market data (format lisible), lance des backtests et récupère les résultats.
- Aucune dépendance Python côté .NET. L'application fonctionne entièrement sans Python.

---

## 11. Interface utilisateur

| Aspect | Décision |
|---|---|
| Framework | **Avalonia** (`ADR-004`) : parité Windows/Linux, rendu Skia accéléré par le GPU. |
| MVVM | **ReactiveUI** (`ADR-013`), adapté aux flux temps réel (observables, limitation de fréquence, échantillonnage). |
| Docking et workspaces | Bibliothèque **Dock** (`ADR-014`), encapsulée derrière nos abstractions de workspace. |
| Éditeur de code | **AvaloniaEdit**, avec autocomplétion et diagnostics Roslyn. |
| Graphiques | Une **bibliothèque existante pour le MVP, derrière une abstraction `IChartSurface`**, remplacée plus tard par un moteur maison dessiné avec Skia (`ADR-005`). Choix de la bibliothèque : voir §17. |
| Fluidité (`UX-05`) | L'UI ne reçoit que des flux conflatés. Les mises à jour sont regroupées et appliquées au rythme de l'affichage. Aucun calcul ni aucune I/O ne s'exécute sur le thread UI. |
| Liaison entre vues (`UX-04`) | Groupes de liaison (par couleur) : une vue publie une sélection (instrument, stratégie, run), les vues du même groupe s'y abonnent. Mécanisme local à l'UI. |
| Dashboards et workspaces (`UX-02`, `UX-03`) | Disposition, vues et groupes de liaison sérialisés en JSON (§7.2) et restaurés au démarrage. |

---

## 12. Plugins et connecteurs

`ADR-011`.

- Tous les plugins sont **internes**, mais **chargés dynamiquement** : chaque plugin ou connecteur est un assembly séparé, découvert au démarrage dans un dossier `plugins/`, avec un manifeste (identifiant, version, processus cibles, dépendances).
- **Un `AssemblyLoadContext` par plugin** : les dépendances d'un connecteur (par exemple le SDK d'un broker) restent confinées à son contexte et ne fuient ni dans le cœur ni dans les autres plugins.
- Un plugin peut contribuer à plusieurs processus :

| Point d'extension | Processus | Exemples |
|---|---|---|
| Vues, view models, commandes, menus | UI | Data manager, Charting, Strategy studio |
| Services | Host | Import de fichiers, contrôle qualité |
| Connecteurs data historiques | Host | Vendor X (historique) |
| Connecteurs temps réel (data, exécution) | Live | Vendor X (temps réel), broker Y, FIX |
| Backends de stockage | Host, Workers | Disque local, NAS |
| Modèles (pricing, remplissage, coûts, optimiseurs) | Tous | Heston, modèle de file d'attente |

- `Njord.Plugins.Abstractions` ne porte que ce qu'un plugin voit du processus, sans type métier (couche des contrats d'application) : son point d'entrée `IPluginRegistration`, qui enregistre ses services avec ses réglages (la section `Njord:Plugins:<id>` de la configuration). Les ports qu'implémente un plugin restent dans leurs modules (`IHistoricalDataProvider` dans `Njord.Data`).

### 12.1 Chargement (décision du 21/12/2026)

- **Dossier.** `plugins/` à côté de l'exécutable du processus (configurable, `Njord:PluginsFolder`), un sous-dossier par plugin : son assembly, son `deps.json`, ses dépendances privées et son manifeste `plugin.json`.
- **Manifeste.** `id` (aussi le nom de sa section de configuration), `version`, `assembly` (fichier du dossier), `processes` (par exemple `["Host"]`), `registration` : le nom complet de son `IPluginRegistration`. Exemple :

```json
{ "id": "massive", "version": "0.1.0", "assembly": "Njord.Connector.Massive.dll",
  "processes": [ "Host" ], "registration": "Njord.Connector.Massive.MassivePluginRegistration" }
```

- **Contexte.** `Njord.Plugins` charge chaque plugin dans son `AssemblyLoadContext`. Un assembly que le processus possède déjà (domaine, modules, contrats) est partagé avec lui, pour que le plugin implémente les ports mêmes du processus ; tout autre dépendance est chargée depuis le dossier du plugin et y reste confinée.
- **Enregistrement (`ADR-023`).** Avant de construire son conteneur, le processus charge les plugins (`AddPlugins`, dans `Njord.Plugins`) et crée l'`IPluginRegistration` de chacun, qui enregistre ses services, par exemple ses fournisseurs contre `IHistoricalDataProvider`. Il lit ses réglages tout de suite : un réglage invalide fait échouer l'enregistrement, et le plugin n'enregistre alors rien. Un plugin illisible, ou dont l'enregistrement échoue, est écarté et journalisé ; les autres fonctionnent.
- **Livraison.** Un host ne référence jamais un plugin : il en dépend seulement à la compilation (`ProjectReference` avec `ReferenceOutputAssembly="false"` et `ShipAsPlugin="true"`), et `build/ShipPlugins.targets` copie la sortie du plugin dans `plugins/<projet>/`. Le Worker est livré de la même façon dans `worker/` (`ShipAsWorker="true"`, `build/ShipWorker.targets`). Les tests d'architecture n'autorisent cette dépendance qu'à un host, et seulement vers un plugin ou un connecteur.
- **Premier plugin.** Le Host charge `Njord.Connector.Massive`. Il compose l'historique (§7.1) : store Parquet dans le dossier de données (`Njord:Data:Folder`, par défaut `Njord/data` dans le dossier local de l'utilisateur), fichier de secrets (`Njord:Data:SecretsFile`, par défaut `Njord/secrets.json` dans son dossier itinérant), référentiel d'instruments (`reference/` dans le dossier de données, §7.2) et fournisseurs des plugins. Rien n'est créé sur le disque avant le premier besoin.

---

## 13. Fondations techniques

| Sujet | Décision |
|---|---|
| Runtime | **.NET 10 LTS** (`ADR-017`), C# dernière version, *nullable* activé, *warnings as errors*. Migration prévue vers .NET 12 LTS. |
| Hébergement, DI, configuration, logging | **Microsoft.Extensions** (Hosting, DependencyInjection, Configuration, Logging) (`ADR-012`), hors du hot path : aucune résolution de dépendance ni aucun log alloué dans la boucle critique. |
| Logs du hot path | Écriture d'événements de log structurés dans l'anneau, mis en forme et écrits par un consommateur dédié. |
| Tests | **xUnit** (unitaires, intégration, architecture) ; **BenchmarkDotNet** (latence, allocations) (`ADR-018`). |
| Validation du pricing | Valeurs de référence (QuantLib, formules fermées, littérature) **figées dans des jeux de tests**. QuantLib n'est jamais une dépendance du produit (`PRC-06`). |
| Multiplateforme | Tout code spécifique à l'OS (IPC, affinité CPU, chemins) reste derrière une abstraction avec une implémentation Windows et une implémentation Linux. La CI exécute les tests sur les deux. |

---

## 14. Dépendances externes autorisées

Toute nouvelle dépendance doit être ajoutée à cette liste, avec sa justification.

| Dépendance | Usage | Périmètre | Justification |
|---|---|---|---|
| Microsoft.Extensions.* | Hosting, DI, configuration, logging | Tous processus, hors hot path ; dans le métier et les contrats d'application, seulement les abstractions qui servent à s'enregistrer (§6.3) | Socle officiel de .NET |
| Microsoft.CodeAnalysis (Roslyn) | Compilation et analyse des stratégies | `Njord.Scripting` uniquement | Seul compilateur C# |
| Microsoft.CodeAnalysis.CSharp (Roslyn) | Analyse syntaxique des sources par les tests d'architecture | `Njord.Architecture.Tests` uniquement | Jamais livré |
| Avalonia | Interface | UI | Parité Windows/Linux |
| ReactiveUI | MVVM réactif | UI | Flux temps réel |
| Dock | Docking, workspaces | UI | Composant complexe, standard de l'écosystème |
| AvaloniaEdit | Éditeur de code | UI | Idem |
| Bibliothèque de graphiques (à choisir) | Charting du MVP | UI, derrière `IChartSurface` | Temporaire, remplacée par un moteur maison |
| ParquetSharp (Apache Arrow C++, bibliothèque native fournie par le paquet) | Format du store de market data | Adaptateur de stockage | Format lisible standard ; écrit et lit les nanosecondes et les décimaux sans conversion, choisi sur mesure contre Parquet.Net |
| SDK des fournisseurs | Connecteurs data et brokers | Plugin du connecteur uniquement | Toléré, confiné à son `AssemblyLoadContext` |
| xUnit v3 (Microsoft Testing Platform), BenchmarkDotNet | Tests et benchmarks | Projets de test uniquement | Jamais livrés |
| System.IO.Pipelines | Lecture et écriture des trames du bus | `Njord.Bus` uniquement | Bibliothèque Microsoft de référence pour les flux d'octets, sans copie ni allocation par trame. Incluse dans .NET : aucun paquet à référencer |
| Microsoft.CodeAnalysis.CSharp (Roslyn), version au plus celle du compilateur du SDK | Générateur des sérialiseurs du bus | `Njord.Serialization.Generators` uniquement (version 4.14, compatible avec le compilateur du SDK), exécuté à la compilation | Jamais livré : seul le code généré est compilé dans les assemblies |

---

## 15. Organisation du code

### 15.1 Solution

```text
Njord/
├── docs/
├── src/
│   ├── Core/
│   │   ├── Njord.Domain/
│   │   ├── Njord.Serialization/       sérialiseur binaire générique du bus, indépendant des messages
│   │   ├── Njord.Contracts/
│   │   ├── Njord.Plugins.Abstractions/
│   │   └── Njord.Composition/         factory de services par clé, partagée par tous les projets
│   ├── Build/
│   │   └── Njord.Serialization.Generators/   générateur Roslyn des sérialiseurs du bus
│   ├── Modules/
│   │   ├── Njord.Data/
│   │   ├── Njord.Reference/
│   │   ├── Njord.Analytics/
│   │   ├── Njord.Pricing/
│   │   ├── Njord.Strategies/
│   │   ├── Njord.Engine/
│   │   ├── Njord.Backtest/
│   │   ├── Njord.Optimization/
│   │   ├── Njord.Execution/
│   │   ├── Njord.Portfolio/
│   │   ├── Njord.Risk/
│   │   ├── Njord.Monitoring/
│   │   └── Njord.Security/
│   ├── Infrastructure/
│   │   ├── Njord.Bus/              bus maison (transports, routeur, sérialisation)
│   │   ├── Njord.Storage/          stores de market data, fichiers, journaux
│   │   ├── Njord.Platform/         abstractions OS (Windows / Linux)
│   │   └── Njord.Scripting/        compilation Roslyn, services de langage, génération de code
│   ├── Hosts/
│   │   ├── Njord.Host/             processus Host
│   │   ├── Njord.Live/             processus Live
│   │   ├── Njord.Worker/           processus Worker
│   │   └── Njord.App/              processus UI (Avalonia)
│   ├── Ui/
│   │   ├── Njord.Ui.Core/          shell, workspaces, groupes de liaison, IChartSurface
│   │   └── Njord.Ui.Controls/      contrôles partagés
│   └── Plugins/
│       ├── Njord.Plugin.DataManager/
│       ├── Njord.Plugin.Charting/
│       ├── Njord.Plugin.StrategyStudio/
│       ├── Njord.Plugin.Trading/
│       └── Njord.Connector.<Fournisseur>/
├── tests/
│   ├── Njord.<Projet>.Tests/       tests techniques : un projet par projet source
│   ├── Njord.Business.Tests/       tests business transverses, un dossier par fonctionnalité
│   └── Njord.Architecture.Tests/   règles de couches et de structure (voir 03-bonnes-pratiques.md)
├── benchmarks/
│   └── Njord.Benchmarks/
└── python/
    └── njord/                      client Python du bus (J2)
```

### 15.2 Conventions

Les règles de code complètes sont dans [03-bonnes-pratiques.md](03-bonnes-pratiques.md). Rappel des règles structurelles :

- **Un fichier, un type, une responsabilité** : chaque fichier déclare un seul type et porte son nom. Les types imbriqués sont sortis dans leur propre fichier ; une classe partielle peut s'étaler sur plusieurs fichiers (`Type.Partie.cs`). La règle vaut aussi pour les tests (faux services, doubles de test).
- Espaces de noms alignés sur les dossiers.
- Chaque module expose ses ports dans un dossier `Ports/` ; ses adaptateurs internes ne sont pas publics.
- Pas d'état statique mutable ; tout passe par l'injection.
- Code du hot path signalé (attribut ou dossier `HotPath/`) et soumis aux règles du §4.2, vérifiées par benchmark.

---

## 16. Journal des décisions d'architecture

| Id | Décision | Alternatives écartées |
|---|---|---|
| ADR-001 | Moteur et UI dans des processus séparés reliés par un message bus ; hot path dans un seul processus isolé. | Processus unique ; un processus par service. |
| ADR-002 | Message bus **maison** : sockets Unix, sérialisation binaire maison générée à la compilation, sans persistance. *Amendé le 20/12/2026 : sockets Unix sur les deux systèmes au lieu des named pipes sous Windows ; bus et sérialiseur génériques, indépendants des messages ; contenu sérialisé par un générateur Roslyn récursif ; pas de version de schéma par message, empreinte des contrats vérifiée à la connexion ; tampon de rejeu en mémoire au lieu de toute persistance.* | NATS, ZeroMQ, gRPC ; `System.Text.Json` (messages 3 à 5 fois plus gros, allocations) ; bus persistant (doublon du journal d'événements, coût de construction). |
| ADR-003 | Hot path sur des anneaux **de type Disruptor**, implémentés en interne. | Boucle mono-thread ; `System.Threading.Channels`. |
| ADR-004 | Interface **Avalonia**. | Uno Platform, web local, rendu maison. |
| ADR-005 | Graphiques : bibliothèque existante derrière une abstraction pour le MVP, moteur maison ensuite. | Maison immédiat ; bibliothèque définitive. |
| ADR-006 | Store de market data : format **lisible et performant**, choisi sur benchmark, derrière `IMarketDataStore`. Candidat : Parquet. *Amendé le 21/12/2026 : Parquet retenu, pour être lisible depuis tout langage et indépendant de la version du modèle (schéma dans le fichier, colonnes par nom, ajout seul) ; bibliothèque .NET choisie sur benchmark : ParquetSharp, Parquet.Net perdant les nanosecondes.* | Base time-series externe ; format colonnaire maison (illisible sans lecteur dédié) ; Arrow IPC (moins fait pour l'archivage) ; Avro (en lignes) ; CSV (sans types, volumineux). |
| ADR-007 | Autres données en **fichiers maison** (JSON, journaux binaires), sans base de données. *Amendé le 21/12/2026 : le store de market data doit pouvoir migrer vers une base de données plus tard, par son port, sans toucher au reste.* | SQLite, LiteDB. |
| ADR-008 | Stratégies : Roslyn + `AssemblyLoadContext` déchargeable ; in-process en live et en backtest, multi-process pour l'optimisation et l'isolation. | Un processus par stratégie. |
| ADR-009 | Prix et quantités en **virgule fixe `long` à échelle globale fixe** (prix 10⁻⁹, quantités 10⁻⁶), pas de cotation porté par l'instrument ; `double` pour les calculs analytiques. *Amendé le 19/12/2026 : échelle globale au lieu d'une échelle par instrument.* | `decimal` partout, `double` partout, échelle par instrument (nombre de ticks). |
| ADR-010 | Horloge injectée ; horodatages en **nanosecondes UTC sur 64 bits**. | `DateTime` / `DateTimeOffset`. |
| ADR-011 | Plugins et connecteurs **chargés dynamiquement**, un `AssemblyLoadContext` par plugin. | Composition statique. |
| ADR-012 | Microsoft.Extensions pour l'hébergement, la DI, la configuration et le logging, hors hot path. | Tout maison. |
| ADR-013 | **ReactiveUI** pour le MVVM. | CommunityToolkit.Mvvm, MVVM maison. |
| ADR-014 | **Dock** et **AvaloniaEdit** pour le docking et l'éditeur de code. | Développement maison. |
| ADR-015 | **Event sourcing** des ordres, exécutions et positions. | État courant + journal séparé. |
| ADR-016 | Architecture **hexagonale par modules**. | Couches classiques, vertical slices. |
| ADR-017 | **.NET 10 LTS**. | .NET 11. |
| ADR-018 | **xUnit** et **BenchmarkDotNet**. | NUnit, MSTest. |
| ADR-019 | Python dans un **processus séparé**, connecté au bus. | pythonnet in-process. |
| ADR-020 | Topologie : **UI, Host, Live (hot path dédié), Workers à la demande**. | Un processus par service ; Host contenant le live. |
| ADR-021 | Éditeur visuel par **génération de code C#**. | Graphe interprété. |
| ADR-022 | Compilation Roslyn sortie du métier dans un projet technique **`Njord.Scripting`** ; couches métier / technique sans dépendance croisée (§6.3). | Roslyn dans `Njord.Strategies`. |
| ADR-024 | **Symbole Njord** à préfixe de classe (`EQ:AAPL.US`, `IDX:SPX`), identifiant daté du schéma `NJORD` ; les codes des fournisseurs sont des identifiants datés d'un schéma par source. Instruments importés d'un fournisseur ou saisis à la main dans les fichiers du référentiel. | Ticker nu ; codes d'un fournisseur pris comme symboles ; symbole figé à vie. |
| ADR-023 | **Composition par projet** : chaque projet enregistre ses services et lit sa configuration dans sa classe d'extension ; une factory par clé à la place des listes de services ; les plugins s'enregistrent eux-mêmes ; conteneur validé au démarrage (§6.3, §12.1). | Composition entière dans les hosts ; `IEnumerable<T>` injecté ; extensions créées par le host avec `IServiceProvider`. |

---

## 17. Questions ouvertes

À trancher au plus tard au début du jalon concerné.

| # | Question | Jalon |
|---|---|---|
| Q1 | Bibliothèque de graphiques du MVP (ScottPlot, LiveCharts2…) : à choisir sur prototype (volumétrie, chandeliers, interactions). | J1 |
| Q2 | Format du store de market data. *Tranchée le 21/12/2026 : Parquet, avec ParquetSharp, Snappy et des groupes de 128 000 lignes (05-format-market-data.md §6).* | J1 |
| Q3 | Schéma de sérialisation du bus : écriture manuelle ou générateur de code source (*source generator*) maison. | J1 |
| Q4 | Distribution de l'application : publication *self-contained*, installeurs Windows et Linux. | J1 |
| Q5 | Faisabilité de l'affinité CPU et de l'isolation de cœurs sous Windows et Linux, et gains mesurés. | J2 |
| Q6 | Politique de gestion des ordres ouverts lorsqu'une stratégie plante en live (annuler, conserver, couvrir). | J2 |
| Q7 | Comportement de Live si le Host est indisponible de façon prolongée (stockage local tampon des données à enregistrer). | J2 |

---

## 18. Dette technique

Ce qui est volontairement laissé en deçà d'une cible, avec ce qu'il faudra faire pour l'atteindre.

| Id | Dette | Cible à terme | Piste | Origine |
|---|---|---|---|---|
| DT-01 | Latence du bus entre processus : p99 de 80 à 90 µs à 100 000 événements/s, pour une cible actuelle de 200 µs. La médiane (32 µs) vient des réveils de thread : un événement passe six fois d'un thread à un autre sur trois processus. | **10 µs au p99** entre deux processus. | Retirer les files intermédiaires (traiter les trames dans la boucle de lecture du socket), puis des threads dédiés qui attendent activement sur chaque lien, sans `async` sur le chemin ; mesurer chaque pas avec `e2e`. | [04-protocole-bus.md](04-protocole-bus.md) §10, mesures du 20/12/2026. |
| DT-02 | Quatre tests de `Njord.Bus.Tests` échouent parfois quand la machine est chargée : `IdempotenceTests.Command_whose_acknowledgement_is_lost_is_sent_again_and_executed_once`, `BoundedQueueTests.Client_that_stopped_reading_is_disconnected_and_the_others_keep_up`, `HandshakeTests.Process_missing_a_catalog_is_refused`, `LivenessTests.Router_frozen_meanwhile_does_not_cut_its_clients`. Mesuré avec quatre suites en parallèle : 4 échecs sur 217 passages, aucun sur 84 au calme. Ils peuvent faire échouer la CI. | Aucun échec sur 400 passages sous la même charge, sans relance automatique ni contrôle affaibli | Chercher pour chacun si le défaut est dans le test ou dans le bus. **D'abord l'accusé de réception perdu** : la commande est exécutée une seule fois et acquittée, mais la ligne de journal « reçue à nouveau » manque (accusé pas toujours perdu, ou ligne écrite après la réponse ?). File bornée : le `Flush` de l'émetteur n'attend sans doute que le routeur, un lecteur ralenti peut donc dépasser 2 000 messages. Les deux autres : message d'échec à capturer | Vérifications de l'étape 13d, 23/12/2026 |
