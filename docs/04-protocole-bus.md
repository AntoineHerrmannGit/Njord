# Njord — Protocole du bus : format binaire

| | |
|---|---|
| **Statut** | Version 14 (22/12/2026) : sérialisation des messages, sujets, enveloppe, routage, transport sur sockets Unix, poignée de main, heartbeats, reconnexion automatique, files d'envoi bornées, rejeu et détection des trous, renvoi et idempotence des commandes, files bornées de bout en bout, mesures (§10), chargement de l'historique par symbole (§11), référentiel d'instruments, splits et dividendes (§12). |
| **Entrées** | [02-architecture.md](02-architecture.md) §3 et `ADR-002` |
| **Lecteurs** | Développeurs du bus et de tout client hors .NET (client Python, J2) |

Ce document décrit les octets échangés sur le bus. Il suffit pour écrire un client dans un autre langage, sans lire le code C#.

---

## 1. Principes

- **Bus et sérialiseur génériques.** Le bus ne connaît aucun message : il transporte un contenu opaque accompagné d'un identifiant de type. `Njord.Serialization` sait écrire n'importe quel type composé de types sérialisables, sans rien savoir des messages de Njord.
- **Généré à la compilation.** Le sérialiseur de chaque type marqué `[BusMessage]` est écrit par le générateur `Njord.Serialization.Generators`. Il n'y a pas de réflexion à l'exécution, et une erreur de contrat bloque la compilation.
- **Pas de persistance, pas de version de schéma.** Les messages ne vivent que pendant l'exécution. Tous les processus d'une installation partagent les mêmes contrats ; ils comparent l'empreinte du catalogue à la connexion (§5).
- **Compact et rapide.** Largeur fixe, petit-boutiste (*little-endian*), aucun nom de champ ni séparateur sur le fil. Un message de taille fixe s'écrit et se lit sans allocation.

---

## 2. Contenu d'un message

Le contenu d'un message est la suite de ses membres, **dans l'ordre des paramètres du constructeur** retenu par le générateur (§4), sans en-tête ni remplissage. Sa taille exacte est connue avant l'écriture (`GetSerializedSize`).

Exemple, `QuoteUpdate` (44 octets) :

| Octets | Membre | Encodage |
|---|---|---|
| 0–3 | `Instrument` | `InstrumentId` → `int32` |
| 4–11 | `Time` | `Timestamp` → `int64`, nanosecondes UTC depuis l'époque Unix |
| 12–19 | `Bid` | `Price` → `int64`, valeur brute (échelle 10⁻⁹) |
| 20–27 | `BidSize` | `Quantity` → `int64`, valeur brute (échelle 10⁻⁶) |
| 28–35 | `Ask` | `Price` → `int64` |
| 36–43 | `AskSize` | `Quantity` → `int64` |

---

## 3. Encodage des valeurs

### 3.1 Primitifs

| Type .NET | Octets | Encodage |
|---|---|---|
| `bool` | 1 | `0` ou `1` ; toute autre valeur est rejetée |
| `byte`, `sbyte` | 1 | octet brut, complément à deux pour `sbyte` |
| `short`, `ushort`, `char` | 2 | entier petit-boutiste ; `char` est son unité UTF-16 |
| `int`, `uint` | 4 | entier petit-boutiste |
| `float` | 4 | IEEE 754 simple précision, petit-boutiste |
| `long`, `ulong` | 8 | entier petit-boutiste |
| `double` | 8 | IEEE 754 double précision, petit-boutiste |
| `Int128`, `UInt128` | 16 | entier petit-boutiste |
| `decimal` | 16 | ses quatre parties `int32` (bas, milieu, haut, drapeaux), comme `decimal.GetBits` |
| `Guid` | 16 | disposition de `Guid.TryWriteBytes` (trois premiers champs petit-boutistes) |
| `DateOnly` | 4 | numéro de jour `int32` (`DayNumber`, 0 = 01/01/0001) |
| `TimeOnly` | 8 | ticks `int64` (100 ns) depuis minuit |
| `TimeSpan` | 8 | ticks `int64` (100 ns) |

### 3.2 Chaînes, énumérations, nullables, listes

| Forme | Encodage |
|---|---|
| `string` | longueur en octets UTF-8 (`int32`), puis les octets UTF-8. |
| `string?` | idem ; une chaîne nulle s'écrit comme la longueur `-1`, sans octet. |
| énumération | sa valeur, dans son type sous-jacent (`byte`, `int`…). |
| `T?` (valeur ou référence) | un octet de présence (`0` absent, `1` présent), puis la valeur si elle est présente. |
| `T[]`, `IReadOnlyList<T>` | le nombre d'éléments (`int32`), puis chaque élément. Les listes peuvent s'imbriquer. |

À la lecture, un nombre d'éléments supérieur à ce que les octets restants peuvent contenir est rejeté avant toute allocation.

### 3.3 Types composés

Tout autre type (record, struct ou classe) est **décomposé récursivement** : ses membres sont écrits les uns après les autres, dans l'ordre des paramètres de son constructeur (§4). Les types du domaine en profitent sans dépendre du sérialiseur : `Price(long Raw)` s'écrit comme un `int64`, `InstrumentId(int Value)` comme un `int32`.

Un message utilisé comme membre d'un autre message est écrit par son propre sérialiseur, sans son identifiant de type.

---

## 4. Règles du générateur

- **Constructeur retenu** : le constructeur public qui a le plus de paramètres, à condition que chacun corresponde, par son nom (casse ignorée) et son type, à une propriété publique lisible. Un constructeur sans paramètre n'est accepté que pour un type sans propriété publique, pour ne jamais perdre d'état en silence.
- **Convertisseurs** : un type qui ne se décompose pas (état privé, constructeur qui ne correspond à aucune propriété) ou qui mérite un encodage plus compact passe par un `IBusConverter<T>`, enregistré pour l'assembly avec `[assembly: BusConverter(typeof(…))]`.
- **Erreurs de compilation** :

| Code | Cause |
|---|---|
| `NJS001` | Le message n'est pas `partial`, est générique ou est imbriqué dans un autre type. |
| `NJS002` | Un membre n'est pas sérialisable : type sans constructeur adapté ni convertisseur, type qui se contient lui-même, tableau multidimensionnel… Le message indique le chemin du membre. |
| `NJS003` | Identifiant de type égal à zéro. |
| `NJS004` | Identifiant de type utilisé par deux messages. |
| `NJS005` | Convertisseur enregistré qui n'implémente pas `IBusConverter<T>` pour exactement un type. |

---

## 5. Identifiants de type et catalogue

- Chaque message porte un identifiant `ushort` strictement positif, déclaré par `[BusMessage(id)]`. Les identifiants de `Njord.Contracts` sont regroupés dans `BusMessageTypeIds`, par plage :

| Plage | Domaine |
|---|---|
| 1–99 | Protocole du bus (connexion, abonnements, accusés de réception, heartbeats) |
| 100–199 | Market data, dont le chargement de l'historique (§11) |
| 200–299 | Backtests (§13) |
| 300–399 | Stratégies |
| 400–499 | Ordres et positions |
| 500–599 | Référentiel d'instruments (§12) |

- Le générateur produit, pour chaque assembly qui déclare des messages, une classe `BusContractCatalog` :
  - `Messages` : la liste des messages, triée par identifiant ;
  - `Fingerprint` : une empreinte FNV-1a sur 64 bits de la description canonique de chaque message (identifiant, nom, membres et leur encodage, récursivement). Deux processus n'échangent des messages que si leurs empreintes sont égales : cela remplace la version de schéma.
  - `Identity` : le nom de l'assembly et l'empreinte (`BusCatalogIdentity`), tels que le processus les déclare au routeur à la connexion (§9.5).

---

## 6. Sujets et motifs

- Un **sujet** nomme le contenu d'un message, jamais son destinataire : segments de lettres ASCII, chiffres, `_` ou `-`, séparés par des points, 255 caractères au plus. Exemples : `md.quote.1842`, `backtest.run.7f3a.progress`.
- Un **motif** désigne une famille de sujets : `*` remplace exactement un segment, `>` (en dernier segment seulement) remplace un ou plusieurs segments restants. `md.quote.*` reçoit `md.quote.1842` mais pas `md.quote` ; `md.>` reçoit `md.quote` et `md.quote.1842`.
- Les sujets commençant par `_inbox.` sont les boîtes privées des clients, qui reçoivent les réponses à leurs commandes et requêtes.

---

## 7. Trame

Une trame est une enveloppe suivie du contenu (§2). Le routeur ne lit que l'enveloppe. Disposition, dans l'ordre :

| Champ | Encodage | Présent pour |
|---|---|---|
| Type de message | `uint16` | toutes |
| Nature | `uint8` : 1 événement, 2 commande, 3 requête, 4 réponse | toutes |
| Envoyé à | `int64`, nanosecondes UTC depuis l'époque Unix | toutes |
| Sujet | chaîne (§3.2) ; pour une réponse, la boîte privée de l'émetteur de la commande ou de la requête | toutes |
| Numéro de séquence | `int64`, à partir de 1, par producteur et par sujet | événement |
| Producteur | `Guid` : le client qui publie, le même à travers ses reconnexions (§9.9) | événement |
| Identifiant du message | `Guid` | commande, requête |
| Boîte de réponse | chaîne | commande, requête |
| Identifiant corrélé | `Guid` : l'identifiant de la commande ou de la requête à laquelle on répond | réponse |
| Contenu | les octets du message, jusqu'à la fin de la trame | toutes |

---

## 8. Routage

| Nature | Destinataires |
|---|---|
| Événement | Tous les abonnements dont le motif correspond au sujet et dont le type de message est celui de la trame. |
| Commande, requête | **Un seul** gestionnaire parmi ceux qui correspondent, choisi à tour de rôle. Sans destinataire, le routeur répond aussitôt par `ReplyFailure` (`NoResponder`). |
| Réponse | La boîte privée de l'émetteur, qui la rapproche de sa commande ou requête par l'identifiant corrélé. |

- **Ordre** : garanti par producteur et par sujet.
- **Recherche des destinataires** : le routeur range les abonnements dans un arbre par segment de sujet, un arbre par nature et type de message (plus un pour les abonnements à tout type). Chaque nœud a ses enfants exacts, un enfant `*` et la liste des abonnements `>` qui s'y arrêtent. Router un message coûte une recherche par segment du sujet, quel que soit le nombre d'abonnements, sans verrou ni allocation. Un changement d'abonnements, rare, reconstruit l'arbre et le publie d'un coup.
- **Livraison aux abonnés lents** : chaque abonnement a sa propre file. En mode `EveryMessage`, il reçoit tout, dans l'ordre (événements métier). En mode `LatestPerTopic`, seul le dernier message de chaque sujet en attente est conservé (flux d'affichage) ; les sujets restent servis dans l'ordre où ils sont devenus en attente.

### 8.1 Messages du protocole (plage 1–99)

| Id | Message | Contenu |
|---|---|---|
| 1 | `ReplyFailure` | `Status` (`uint8` : 2 pas de destinataire, 4 échec du gestionnaire, 5 gestionnaire occupé, §9.8), `Error` (chaîne) |
| 2 | `CommandAcknowledgement` | `IsAccepted` (booléen), `Reason` (chaîne nullable) |

La réponse à une commande est un `CommandAcknowledgement`. Celle d'une requête est le message attendu, ou un `ReplyFailure` à la place. L'expiration du délai est constatée par l'émetteur seul ; elle ne circule pas sur le bus.

---

## 9. Transport sur sockets Unix

Le routeur du Host écoute sur un **socket Unix**, le même mécanisme sous Windows (10 1803 et plus) et sous Linux. Chaque processus y ouvre une connexion par `SocketBusConnector` ; le routeur est `SocketBusRouter`. Le routeur en mémoire (`InMemoryBusHub`) suit exactement les mêmes règles, sans socket.

### 9.1 Adresse

- Un socket Unix est adressé par un **chemin de fichier** : un fichier spécial et vide, créé par le routeur à son démarrage, par lequel les processus se connectent. Aucune donnée n'y est écrite ; les droits du dossier décident qui peut se connecter.
- Chemin par défaut, configurable : `%LOCALAPPDATA%\Njord\bus.sock` sous Windows, `~/.local/share/Njord/bus.sock` sous Linux (`BusSocketPath.Default`). Le système limite ce chemin à 107 octets UTF-8 : un chemin plus long est refusé au démarrage, avec un message qui demande d'en configurer un plus court.
- Un fichier laissé par un routeur arrêté brutalement est supprimé au démarrage, après avoir vérifié qu'aucun routeur ne répond derrière. Un second routeur sur le même chemin est refusé. Le routeur supprime son fichier à l'arrêt.

### 9.2 Messages du socket

Le flux d'octets est découpé en messages, chacun préfixé par sa longueur :

| Champ | Encodage |
|---|---|
| Longueur | `uint32` : nombre d'octets qui suivent, 16 Mio au plus (au-delà, le flux est considéré comme corrompu et la connexion fermée) |
| Code | `uint8`, voir ci-dessous |
| Champs du code | selon le code |

| Code | Sens | Message | Champs |
|---|---|---|---|
| 1 | client → routeur | `Publish` : trame à router | la trame (§7) |
| 2 | routeur → client | `Deliver` : trame pour un abonnement | identifiant de l'abonnement (`int64`), la trame |
| 3 | client → routeur | `Subscribe` | identifiant (`int64`), nature (`uint8`), type de message (`uint16`, 0 pour tout type), motif (chaîne) |
| 4 | client → routeur | `Unsubscribe` | identifiant de l'abonnement (`int64`) |
| 5 | client → routeur | `Flush` | identifiant (`int64`) |
| 6 | routeur → client | `Flushed` | identifiant du `Flush` (`int64`) |
| 7 | client → routeur | `Hello` : premier message obligatoire | version du protocole du socket (`uint16`, 3 aujourd'hui) ; puis : silence après lequel le client demande à être considéré mort (`uint32`, millisecondes), nombre de catalogues (`int32`), et pour chacun : nom (chaîne) et empreinte (`uint64`) |
| 8 | routeur → client | `Welcome` : connexion acceptée | silence après lequel le routeur demande à être considéré mort (`uint32`, millisecondes) |
| 9 | routeur → client | `Rejected` : connexion refusée, puis fermée | raison (chaîne) |
| 10 | les deux sens | `Heartbeat` : l'émetteur est vivant | aucun |
| 11 | client → routeur | `Replay` : redemande des événements manqués (§9.9) | identifiant de la demande (`int64`), abonnement (`int64`), début de l'abonnement (`int64`, nanosecondes UTC), seulement les sources listées (`uint8`, 1 ou 0), nombre de positions (`int32`), et pour chacune : producteur (`Guid`), sujet (chaîne), dernier numéro reçu (`int64`) |
| 12 | routeur → client | `Replayed` : les événements encore présents ont été livrés | identifiant de la demande (`int64`), nombre de trous (`int32`), et pour chacun : producteur (`Guid`), sujet (chaîne, vide pour « tout peut manquer »), premier et dernier numéro manquants (`int64`, 0 si inconnu) |

- Le routeur traite les messages d'un client un par un, dans l'ordre d'arrivée. Un abonnement est donc actif pour tout ce que ce client envoie ensuite ; `Flush` / `Flushed` permet d'attendre que le routeur ait tout traité (`IMessageBus.FlushAsync`), par exemple avant qu'un service s'annonce prêt.
- Une trame qui correspond à plusieurs abonnements d'un même client lui est envoyée une fois par abonnement.
- Un message malformé ou inattendu (code inconnu, code réservé à l'autre sens) ferme la connexion.

### 9.3 Écriture et lecture

- Chaque connexion a une **file d'envoi** et deux boucles : la lecture découpe les messages avec `System.IO.Pipelines` ; l'écriture vide la file puis ne vide le tampon du socket que lorsque la file est vide. Sous charge, des centaines de messages partent en un seul appel système ; au calme, chaque message part aussitôt.
- Le routeur n'attend jamais un client : un client lent ne ralentit ni le routeur ni les autres clients. La file d'envoi de chaque connexion est **bornée** (§9.8).
- Si le routeur s'arrête, ou se fige (§9.6), le client le journalise et se reconnecte seul (§9.7) ; entre-temps, tout envoi échoue par une `BusDisconnectedException` explicite.

### 9.4 Arrêt propre d'un client

Un client qui s'arrête (`BusClient.DisposeAsync`), ou qui abandonne un seul abonnement, ne perd rien de ce qui lui a déjà été routé. L'ordre est :

1. **Désabonnement** : le routeur cesse de lui router des messages ; les commandes suivantes vont aux autres gestionnaires.
2. **Flush** : une fois le désabonnement traité par le routeur, plus rien de nouveau n'arrive.
3. **Fermeture** : les gestionnaires traitent les messages déjà en file, puis s'arrêtent. Passé un délai de 5 secondes, le gestionnaire est annulé et le reste de la file abandonné, avec un journal.
4. **Déconnexion** : la connexion est fermée ; les commandes et requêtes encore en attente de réponse sont annulées.

Un gestionnaire encore en cours peut donc toujours envoyer sa réponse. Si le routeur est déjà perdu, une réponse impossible à envoyer est journalisée, sans interrompre l'arrêt.

### 9.5 Poignée de main

- Le premier message d'un client est obligatoirement `Hello`. Il porte la version du protocole du socket (`TransportCodec.ProtocolVersion`, 2 aujourd'hui), le silence après lequel le client demande à être considéré mort (§9.6) et les **catalogues** du processus (`BusCatalogSet`) : l'identité de chaque assembly de contrats qu'il utilise, le catalogue du protocole du bus (`Njord.Bus`) étant toujours inclus.
- Le routeur compare avec les siens : **même version et exactement les mêmes catalogues**, même nom et même empreinte. Sinon il répond `Rejected` avec la raison (catalogue qui diffère, qui manque au processus, ou inconnu du routeur ; version du protocole) puis ferme la connexion, et continue de servir les autres processus. Côté client, `ConnectAsync` lève une `BusHandshakeException` qui porte cette raison.
- La version vient en premier et décide de la suite du message : d'une version à l'autre, seul ce premier champ est garanti. Le routeur peut donc toujours refuser un client d'une autre version en disant pourquoi.
- Un client qui envoie autre chose avant `Hello` est déconnecté sans réponse ; un client qui n'envoie rien est déconnecté passé le délai de poignée de main (5 secondes par défaut), avec un journal. Un routeur qui ne répond pas dans ce délai fait échouer la connexion.
- Les clients internes au processus du routeur (services du Host) passent par `SocketBusRouter.LocalConnector`, sans socket ni poignée de main : ils sont construits avec le routeur.

---

### 9.6 Vivacité : heartbeats et processus morts

Un processus figé (interblocage, boucle sans fin, machine saturée) garde son socket ouvert : sans signe de vie, le routeur continuerait de lui router des requêtes et chaque appelant attendrait tout son délai. Chaque bout surveille donc l'autre, une fois la poignée de main faite (`BusLiveness`) :

| Réglage | Défaut | Rôle |
|---|---|---|
| `HeartbeatInterval` | 5 s | Un bout qui n'a rien envoyé pendant cet intervalle envoie un `Heartbeat`. C'est aussi la période de vérification. Une connexion chargée n'en envoie aucun. |
| `DeadAfter` | 1 min | Silence après lequel ce processus demande à être considéré mort, annoncé à l'autre bout dans `Hello` ou `Welcome`. |
| `DeadAfterUnderDebugger` | 30 min | Remplace `DeadAfter` quand un débogueur est attaché à la connexion : un processus arrêté sur un point d'arrêt n'est pas coupé. |
| `HandshakeTimeout` | 5 s | Attente maximale de la poignée de main, des deux côtés. |

- Chaque bout applique le délai que **l'autre** a annoncé : le routeur tolère longtemps un client débogué, un client tolère longtemps un Host débogué.
- Tout ce qui arrive compte comme signe de vie, pas seulement les heartbeats, qui sont consommés par le lien sans atteindre la session.
- Un bout resté silencieux plus longtemps que son délai est déclaré mort à la vérification suivante, donc entre `DeadAfter` et `DeadAfter + HeartbeatInterval` : la connexion est fermée par une `TimeoutException`. Côté routeur, ses abonnements sont retirés et ses commandes vont aux autres gestionnaires ; côté client, tout envoi échoue par une `IOException`.
- Un processus dont la propre vérification arrive très en retard (plus de deux intervalles) a été figé lui-même (point d'arrêt, veille, longue pause) : ce que l'autre bout a envoyé attend peut-être, non lu, dans le socket. Il recommence alors à compter le silence au lieu de couper la connexion.
- Limite : le délai est annoncé à la connexion. Un débogueur attaché ensuite n'est pris en compte qu'à la connexion suivante (§9.7).
- Le Host règle ces délais dans la section `Njord:Bus` de sa configuration ; des délais incohérents (mort avant deux heartbeats, par exemple) l'empêchent de démarrer.

### 9.7 Reconnexion automatique

Le Host peut redémarrer (plantage, mise à jour, fermeture par l'utilisateur) pendant que l'UI et les autres processus tournent. La connexion d'un client (`SocketBusConnector`) survit donc à la perte de son socket, sans que `BusClient` ni les services le voient :

- **Abonnements conservés** : la connexion garde les abonnements déclarés, y compris la boîte de réception des réponses. À la reconnexion, elle refait la poignée de main puis les redéclare tels qu'ils sont à ce moment : un abonnement pris pendant la coupure est déclaré, un abonnement abandonné ne l'est plus.
- **Envoi hors connexion** : `PublishAsync` et `FlushAsync` échouent aussitôt par une `BusDisconnectedException` (dérivée d'`IOException`). Rien n'est gardé en mémoire : l'appelant sait que rien n'est parti et décide. Les événements manqués pendant la coupure sont rattrapés (§9.9). Les commandes et les requêtes, elles, attendent la reconnexion et sont renvoyées dans leur délai (§9.10).
- **Rythme** (`BusReconnection`) : une première tentative aussitôt, puis des attentes de 100 ms, 200 ms, 400 ms… jusqu'à 5 s, sans fin. Chaque attente varie de ±20 %, pour que les processus ne frappent pas tous ensemble au redémarrage du Host.
- **Host pas encore démarré** : la première connexion (`ConnectAsync`) attend au même rythme, jusqu'à ce que le Host réponde ou que l'appelant annule ; un journal signale l'attente.
- **Refus** : si le Host, redémarré avec d'autres contrats, refuse la reconnexion, le client cesse de retenter, passe à l'état `Refused` et le journalise en critique. Seul un redémarrage du processus dans la bonne version peut rejoindre le bus. Les envois échouent alors en donnant la raison du refus.
- **État** : `IMessageBus.ConnectionState` (`Connected`, `Reconnecting`, `Refused`, `Closed`) et l'événement `ConnectionStateChanged`, par exemple pour afficher « En attente du Host » dans l'UI. Une connexion en mémoire est toujours `Connected` jusqu'à sa fermeture.
- La poignée de main étant refaite à chaque reconnexion, le délai de vivacité annoncé (§9.6) tient compte d'un débogueur attaché entre-temps.

### 9.8 Files d'envoi bornées

Chaque bout d'une connexion a une file d'envoi bornée (`BusQueueLimits`, dans `SocketBusSettings`) : **64 Mio et 100 000 messages** par défaut, la file étant pleine dès que l'une des deux bornes est atteinte.

- **Mesure** : la place d'un message est réservée quand il entre dans la file, et libérée une fois ses octets écrits dans le socket. L'écriture se fait par lots de 64 Kio au plus : le tampon d'écriture ne peut donc pas contourner la borne. Un message plus gros que la borne part quand il est seul dans la file.
- **Messages de contrôle** (abonnements, flush, poignée de main, heartbeats) : toujours admis, car peu nombreux et petits.
- **Côté routeur** : le routeur n'attend jamais un client, ce qui ralentirait tous les autres. Un client dont la file atteint la borne lit trop lentement : il est **déconnecté** aussitôt, sa file abandonnée, avec un journal (`ClientTooSlow`). Il se reconnecte seul (§9.7) et rattrape les événements de sa file abandonnée (§9.9).
- **Côté client** : un envoi (`PublishAsync`, `SendAsync`, `RequestAsync`, réponses comprises) **attend qu'il y ait de la place**, en respectant son `CancellationToken`. Un producteur trop rapide pour un routeur lent ou figé est ainsi ralenti au lieu de remplir la mémoire. Si la connexion est perdue pendant l'attente, l'envoi échoue par `BusDisconnectedException`, ou, si la place s'est libérée juste avant la perte, part dans la file et se perd avec elle, comme tout message déjà en file.
- Le Host règle ses bornes dans la section `Njord:Bus` de sa configuration (`MaximumQueueBytes`, `MaximumQueueMessages`).
- **Files de distribution d'un client** (une par abonnement, entre le socket et le gestionnaire) : un gestionnaire lent ne ralentit jamais le socket, les autres abonnements du processus, ni ses réponses et ses heartbeats. Le dépassement est journalisé (`SubscriptionFellBehind`), une fois par épisode.
  - **Abonnement à tous les événements** (`EveryMessage`) : au plus **10 000 événements** en attente, réglable par abonnement (`SubscriptionOptions.MaximumQueuedMessages`). Au-delà, les nouveaux événements sont écartés jusqu'à ce que le gestionnaire ait rattrapé la moitié de sa file. Ils lui sont alors signalés comme des trous, un par source (§9.9 : sujet, producteur, premier et dernier numéros écartés), à leur place dans le flux : après les événements reçus avant eux et avant ceux reçus après. Ils ne sont pas rejoués : ce serait remettre dans la file ce qu'elle n'a pas pu absorber. Le service se resynchronise par un snapshot. Les trous trouvés au rattrapage sont toujours admis et ne comptent pas dans la borne.
  - **Abonnement au dernier état par sujet** (`LatestPerTopic`) : déjà borné par son nombre de sujets, sans autre borne.
  - **Gestionnaire de commandes, répondeur** : même borne de 10 000 messages. Au-delà, la commande ou la requête reçoit **aussitôt** une `ReplyFailure` de statut **`Busy`**, sans que le gestionnaire soit appelé ni que la commande soit retenue comme traitée (§9.10). L'émetteur sait qu'elle n'a pas été exécutée, et décide de réessayer.

### 9.9 Rejeu et détection des trous

Le routeur ne garantit pas qu'un client reçoive tout : une coupure, un client trop lent déconnecté, un redémarrage du Host perdent des événements. C'est le **client** qui sait où il en est, demande ce qui lui manque, et choisit sa façon de rattraper. Le routeur, lui, garde un tampon et répond.

- **Numérotation** : chaque client tire au démarrage une identité de producteur (un `Guid`), qu'il garde à travers ses reconnexions et écrit dans chaque événement (§7). Ses événements sont numérotés à partir de 1, par sujet. Un trou est donc un saut dans les numéros d'un même producteur sur un même sujet (une « source »).
- **Tampon de rejeu du routeur** (`BusReplayLimits`, dans `SocketBusSettings`) : les événements seulement, en mémoire, jamais sur disque. Il garde au plus **1 000 événements par sujet**, et en tout **256 Mio et 5 minutes** ; le plus ancien part dès qu'une borne est dépassée. Chaque événement est daté par l'horloge du routeur à son enregistrement. Pour chaque source, le routeur se souvient aussi, tant qu'il tourne, du premier numéro reçu et du dernier évincé : il peut ainsi dire ce qui est perdu pour de bon.
- **Demande de rejeu** (`Replay`) : pour un abonnement déjà déclaré, le client donne le début de l'abonnement et, pour chaque source dont il a reçu quelque chose, le dernier numéro reçu. Le routeur livre, comme des `Deliver` ordinaires et dans l'ordre où il les a enregistrés, les événements du tampon qui correspondent à l'abonnement, enregistrés depuis son début, et postérieurs à la position donnée (toute la source si le client ne la connaît pas, sauf si la demande se limite aux sources listées). Il répond ensuite `Replayed` avec les trous qu'il ne peut pas combler. Ces envois attendent que la file du client soit sous la moitié de sa borne (§9.8) : l'autre moitié reste au flux en direct, et un gros rejeu ne fait jamais passer le client pour trop lent.
- **Trous signalés par le routeur** : événements évincés depuis le début de l'abonnement ; et, si le routeur a démarré après le début de l'abonnement (Host redémarré), « **tout peut manquer** » (sujet vide, producteur vide), ainsi que les numéros d'une source antérieurs au premier qu'il a reçu.
- **Stratégie de rattrapage**, choisie par abonnement (`SubscriptionOptions.CatchUp`) :
  - `Replay` (par défaut) : à un saut de numéros, le client retient les événements suivants de cette source et redemande au routeur ceux qui manquent, puis livre tout dans l'ordre. Après une reconnexion, une seule demande couvre toutes les sources de l'abonnement ; ce qui arrive en direct entre-temps est retenu. Ce que le routeur n'a plus est signalé comme un trou, à sa place dans le flux ; quand tout peut manquer, seul ce trou-là est signalé. Un doublon (reçu en direct et rejoué) est écarté.
  - `ReportOnly` : le trou est signalé aussitôt, sans rien redemander, et le flux continue ; après une reconnexion, « tout peut manquer » est signalé. Pour un service qui recharge toujours un snapshot.
  - `Ignore` : aucun suivi, pour un écran qui n'affiche que la dernière valeur.
- **Signalement d'un trou** (`BusGap` : sujet, producteur, premier et dernier numéro manquants, 0 si inconnu) : journalisé, puis événement `IMessageBus.GapDetected`, puis gestionnaire de l'abonnement (`SubscriptionOptions.OnGap`), tous à la place du trou dans le flux de l'abonnement, après les événements reçus avant lui et avant ceux reçus après. Le service y demande un snapshot au service propriétaire.
- **Horloges** : le client date le début de ses abonnements, le routeur ses enregistrements, chacun avec son `IClock`. Sur le poste, c'est la même horloge système.
- Le Host règle son tampon dans la section `Njord:Bus` (`ReplayMaximumEventsPerTopic`, `ReplayMaximumBytes`, `ReplayMaximumAge`).
- Limite : le souvenir des sources (quelques dizaines d'octets chacune) grandit avec le nombre de couples producteur-sujet tant que le routeur tourne. Un processus qui redémarre devient un nouveau producteur.

### 9.10 Renvoi et idempotence des commandes

Quand la connexion est perdue avant l'accusé de réception d'une commande, l'émetteur ne peut pas savoir si elle a été exécutée. Le bus la renvoie donc, et s'assure qu'elle ne soit exécutée qu'une fois.

- **Clé d'idempotence** : l'identifiant de message (`Guid` version 7) que porte toute commande (§7). Il reste le même à chaque renvoi.
- **Renvoi** (`SendAsync`, `RequestAsync`) : une commande ou une requête envoyée pendant une coupure attend la reconnexion au lieu d'échouer. Une commande ou une requête déjà partie est renvoyée dès que la connexion sur laquelle elle était partie est perdue et qu'une nouvelle est établie. Sur une connexion qui ne coupe pas, rien n'est renvoyé : le socket ne perd rien. Le délai donné par l'appelant borne le tout ; au-delà, le résultat est `TimedOut`. Un refus du Host ou la fermeture du client font échouer l'attente par `BusDisconnectedException`.
- **Déduplication par le bus** : le client d'un gestionnaire de commandes se souvient des commandes reçues et de la réponse rendue (`CommandDeduplicationLimits` : **10 min et 100 000 commandes** par défaut, la plus ancienne oubliée d'abord ; réglable à la connexion du client). Une copie reçue à nouveau obtient la même réponse sans que le gestionnaire soit rappelé ; une copie arrivée pendant le traitement de la première attend sa réponse. Un échec du gestionnaire est rendu de même : la commande n'est pas réessayée. Un traitement interrompu par l'arrêt du client est oublié : une copie sera traitée.
- **Clé exposée** : le gestionnaire reçoit l'identifiant dans `MessageContext.MessageId`. Cette mémoire du bus est perdue au redémarrage du processus du gestionnaire, et elle est propre à chaque processus : si plusieurs gestionnaires se partagent un sujet, une copie peut aller à un autre. Un service dont les commandes ont un effet durable (ordres, réservations) garde donc lui-même l'identifiant dans son état ou son journal, et ignore une commande déjà vue.
- **Requêtes** : renvoyées de même, mais sans déduplication, une requête n'ayant pas d'effet ; le répondeur peut la traiter deux fois, sous le même identifiant.

---

## 10. Mesures

Le projet `benchmarks/Njord.Benchmarks` mesure le bus. Il n'est jamais livré.

- **Mesures fines** (BenchmarkDotNet, `--filter *`) : le routage selon le nombre d'abonnements, comparé à un simple parcours de tous les abonnements ; l'écriture et la lecture d'une cotation et de sa trame ; le coût du tampon de rejeu dans le routeur, du suivi des numéros dans le client, et de la mémoire des commandes.
- **Mesure de bout en bout** (`e2e`) : le processus de mesure fait tourner le routeur, comme le Host. Il relance son propre exécutable deux fois : un abonné, qui reçoit toutes les cotations comme un écran, et un publieur, qui publie des cotations sur 100 instruments. Ce sont de vrais processus, reliés par le socket Unix. Tous lisent le même compteur haute résolution de la machine : l'abonné calcule ainsi, pour chaque événement, le temps écoulé depuis sa publication jusqu'à son gestionnaire. Les premiers événements ne sont pas mesurés (chauffe). La mesure rapporte aussi les pauses du ramasse-miettes de chaque processus.
- **CI** : chaque mesure tourne une fois, brièvement et sans seuil (`--job Dry --inProcess`, `e2e --quick`), pour qu'elle reste utilisable. Les machines de CI sont trop bruyantes pour juger d'une régression : les vraies mesures se lancent sur un poste.

```shell
dotnet run --project benchmarks/Njord.Benchmarks -c Release -- --filter *
dotnet run --project benchmarks/Njord.Benchmarks -c Release -- e2e
```

### 10.1 Cibles

Pour le bus entre deux processus, du publieur au gestionnaire de l'abonné :

- **Débit** : au moins **100 000 événements par seconde**.
- **Latence, cible actuelle** : **p99 ≤ 200 µs à 100 000 événements par seconde**. Retenue le 20/12/2026 après la mesure (§10.2), qui la tient avec de la marge.
- **Latence, à terme** : **10 µs au p99**, la cible visée au départ. Elle demande de refondre le transport : inscrite en dette technique ([02-architecture.md](02-architecture.md) §18, `DT-01`).

Le chemin critique (`NF-01`) garde sa propre cible, la microseconde, dans un seul processus et sans IPC.

### 10.2 Résultats du 20/12/2026

Poste : AMD Ryzen 9 9900X (12 cœurs, 24 threads), 62 Go, Windows 11, .NET 10.0.16, Release.

**Mesures fines** (moyennes) :

| Mesure | Résultat |
|---|---|
| Routage d'un événement par l'arbre, 100 / 1 000 / 10 000 abonnements | 41 ns / 41 ns / 41 ns, sans allocation |
| Routage d'un événement en parcourant tous les abonnements | 0,9 µs / 9,7 µs / 97 µs |
| Routage d'une commande vers un seul gestionnaire (arbre) | 62 à 69 ns, sans allocation |
| Écriture / lecture d'une cotation | 9 ns / 12 ns, sans allocation |
| Écriture / lecture d'une trame d'événement | 14 ns / 42 ns (168 octets alloués à la lecture) |
| Routage seul / enregistrement pour le rejeu et routage (tampon plein) | 48 ns / 156 ns, sans allocation au-delà de la trame reçue (avant correctif : 195 ns, et des objets promus jusqu'en génération 2) |
| Livraison seule / suivi des numéros et livraison (client) | 14 ns / 39 ns |
| Mémoire des commandes pleine : nouvelle commande / copie reconnue | 200 ns (96 octets alloués) / 30 ns |

**Bout en bout**, du publieur à l'abonné par le routeur, latences en µs. Le routeur tourne comme le Host (GC serveur, tampon de rejeu en octets, §10.4) ; l'abonné et le publieur gardent le GC de station de travail :

| Scénario | Reçus par seconde | p50 | p90 | p99 | p99,9 | Pauses du GC du routeur |
|---|---:|---:|---:|---:|---:|---|
| Débit, au plus vite (1 000 000 événements) | 616 000 à 707 000 | (file d'attente) | | | | 8 à 12 ms |
| 10 000 événements/s (100 000 mesurés) | 10 000 | 32 | 46 | 83 à 105 | 205 à 412 | 2 à 6 ms |
| 100 000 événements/s (1 000 000 mesurés) | 100 000 | 32 à 34 | 50 | 77 à 90 | 142 à 298 | 7 à 19 ms, en collections courtes |

Au plus vite, la latence ne mesure que l'attente dans les files : elle n'a pas de sens. Les fourchettes viennent de plusieurs passages.

Avant correctif (tampon de rejeu en objets, GC de station de travail partout) :

| Scénario | p50 | p99 | p99,9 | Pauses du GC du routeur |
|---|---:|---:|---:|---|
| 10 000 événements/s | 38 | 100 à 137 | 10 700 | 42 ms (4 collections) |
| 100 000 événements/s | 33 à 35 | 11 800 | 15 200 | 383 ms (39 collections de génération 1, 13 de génération 2) |

### 10.3 Analyse

- **Arbre de routage** : son coût ne dépend pas du nombre d'abonnements (41 ns de 100 à 10 000), alors que le parcours de la liste croît linéairement (97 µs à 10 000). **Aucun index supplémentaire n'est justifié.**
- **Débit** : plus de 600 000 événements par seconde, au-delà de la cible de 100 000.
- **Médiane** : environ 32 µs. Un événement traverse trois processus et passe six fois d'un thread à un autre (file d'envoi, écriture sur le socket, lecture, file de chaque abonnement). Chaque réveil d'un thread en attente coûte quelques microsecondes. Le routage et la sérialisation ne comptent que pour moins d'une microseconde.
- **Queue de distribution, avant correctif** : les pics de 10 à 15 ms venaient des **pauses du ramasse-miettes du routeur**. Son tampon de rejeu gardait jusqu'à 100 000 événements vivants (1 000 par sujet), sous forme d'objets (entrée, trame, sujet) : chaque collection devait les promouvoir, pour environ 10 ms chacune. Les autres processus ne marquaient presque pas de pause. Le GC serveur seul faisait tomber le p99 à 0,35 ms, mais chaque pause durait toujours environ 10 ms.
- **Après correctif** : le p99 à 100 000 événements/s passe de 11,8 ms à **moins de 90 µs**, le p99,9 de 15 ms à moins de 0,3 ms. Le GC serveur du routeur ne change plus rien de mesurable, ni en bien ni en mal : ses collections sont devenues courtes.
- **Cibles** : le débit et la cible actuelle de latence sont tenus. La cible de 10 µs au p99 **ne l'est pas**, de loin : la médiane seule est à 32 µs, et le p99 à 80 µs environ. Avec une conception asynchrone, chaque saut de thread attend un réveil. Pour l'atteindre, chaque processus devrait consacrer des threads qui tournent sans jamais dormir. Le chemin critique (`NF-01`) reste dans un seul processus, sans IPC ([02-architecture.md](02-architecture.md) §1, principe 2).

### 10.4 Correctifs

- **Tampon de rejeu en octets** : chaque sujet écrit les trames de ses événements les unes après les autres dans son propre anneau d'octets, qui grandit au besoin et se réduit quand il se vide. L'index de chaque événement est une structure sans référence. Comme chaque éviction retire le plus ancien événement d'un sujet, chaque sujet est une file. Les sujets sont classés par ancienneté de leur premier événement pour trouver le plus ancien de tout le tampon. Le ramasse-miettes ne voit plus que deux tableaux par sujet, quel que soit le nombre d'événements. Une trame rejouée est copiée hors de l'anneau. La mémoire réelle d'un sujet peut atteindre environ quatre fois ses octets vivants (croissance par doublement, réduction au quart) ; la borne de 256 Mio compte les octets vivants.
- **GC serveur dans le Host** : réglé dans le projet du Host. DATAS adapte le nombre de tas à la charge.

---

## 11. Chargement de l'historique (plage 100–199)

Un processus (interface, Worker de backtest…) demande au Host de rendre lisibles des jours d'un instrument, nommé par son symbole Njord. Le Host, **seul écrivain** du dossier de données, télécharge ce qui manque ([02-architecture.md](02-architecture.md) §7.1). **Les données elles-mêmes ne passent jamais par le bus** : chaque processus lit les fichiers Parquet du dossier de données, en lecture seule. Sur ce poste, lire un jour d'un million de transactions prend environ 30 ms depuis un fichier, contre environ 1,5 s au débit maximal du bus (§10.2). Le bus ne porte que la commande et l'avancement (décision du 21/12/2026).

| Id | Message | Genre | Contenu |
|---|---|---|---|
| 110 | `LoadHistory` | commande | `LoadId` (`Guid`, choisi par l'émetteur), `Symbol` (`EQ:AAPL.US`…), `SymbolDay` (`DateOnly` nullable : le jour où le symbole désigne l'instrument ; aujourd'hui par défaut), `DataType` (`trades`, `quotes`, `bars-1m`…), `Source` (`MASSIVE`…), `FirstDay` et `LastDay` (`DateOnly`, inclus) |
| 111 | `HistoryDayReady` | événement | `LoadId`, `Day`, `EventCount`, `IsComplete`, `WasDownloaded` |
| 112 | `HistoryLoadFinished` | événement | `LoadId`, `Outcome` (`Succeeded`, `NoProvider`, `ProviderFailed`, `Interrupted`, `Failed`), `Reason` (chaîne nullable), `FirstMissingDay` et `LastMissingDay` (nullables) |
| 113 | `HistoryLoadStarted` | événement | `LoadId`, `Instrument` (`InstrumentId`, sous lequel lire les fichiers), `FirstDay` et `LastDay` retenus, `Symbols` (liste de `Symbol`, `FirstDay`, `LastDay` : les noms successifs de l'instrument) |

Sujets (`HistoryTopics`) :

| Sujet | Message |
|---|---|
| `history.load` | `LoadHistory`, traitée par le Host |
| `history.load.<LoadId>.started` | `HistoryLoadStarted` |
| `history.load.<LoadId>.day` | `HistoryDayReady` |
| `history.load.<LoadId>.finished` | `HistoryLoadFinished` |

Déroulement :

**Symbole et continuité** (décision du 22/12/2026). Le symbole, lu à sa date, désigne l'**instrument**, pas seulement les jours où il portait ce nom. L'historique remonte donc sous ses anciens symboles : `EQ:META.US` demandé de 2020 à 2026 interroge le fournisseur avec `FB`, puis `META`, et range tout sous le même `InstrumentId`. `HistoryLoadStarted` donne les noms successifs, dont les limites sont les jours de raccord. Un ancien symbole se lit à une date où il servait (`EQ:FB.US`, `SymbolDay` = 01/06/2021). Les jours où l'instrument n'existait pas (avant sa cotation, après l'échéance d'un future) sont écartés. Les prix sont enregistrés **bruts** : l'ajustement des opérations sur titres se fait à la lecture, à la demande, jamais dans les fichiers.

1. L'émetteur s'abonne à `history.load.<LoadId>.*`, puis envoie la commande. Un écran qui suit tous les chargements s'abonne à `history.load.*.*`.
2. Le Host répond aussitôt : acceptée, ou refusée avec la raison (type de données inconnu, nom de source invalide, symbole mal écrit, absent du référentiel ou d'une autre période, instrument inexistant sur ces jours, dernier jour avant le premier, plus de 11 000 jours, identifiant déjà en cours, Host en arrêt). Le chargement se poursuit en arrière-plan.
   Pour une action ou un ETF, le Host met d'abord à jour les splits et dividendes, sauf si la source a répondu depuis moins d'un jour, et l'annonce par `CorporateActionsUpdated` (§12), l'identifiant étant le `LoadId`. Un échec n'empêche pas le chargement.
3. **Un événement par jour prêt** (décision du 21/12/2026) : d'abord les jours déjà enregistrés complets, puis chaque jour téléchargé, dans l'ordre, dès qu'il est écrit. Un consommateur peut lire un jour dès son événement, sans attendre la fin. Un jour pas encore commencé n'est jamais annoncé ; un jour non réglé est annoncé incomplet.
4. Un `HistoryLoadFinished` clôt le chargement. En cas d'échec, il nomme les jours manquants ; les jours déjà annoncés restent lisibles. Un chargement en cours à l'arrêt du Host se clôt `Interrupted`.

Deux chargements d'une même série ne téléchargent qu'une fois : le second attend le premier, puis trouve les jours enregistrés.

---

## 12. Référentiel d'instruments (plage 500–599)

Le Host est le **seul écrivain** du référentiel ([02-architecture.md](02-architecture.md) §7.2). Les autres processus l'interrogent par des requêtes et lui demandent des imports par une commande (`InstrumentReferenceService`).

| Id | Message | Genre | Contenu |
|---|---|---|---|
| 500 | `ResolveInstrument` | requête | `Symbol`, `Day` (nullable, aujourd'hui par défaut) |
| 501 | `ResolvedInstrument` | réponse | `Instrument` (nullable : `InstrumentId`, dernier symbole, nom), `Reason` (nullable : pourquoi il n'y en a pas) |
| 502 | `SearchInstruments` | requête | `Text` (symbole, code chez un fournisseur ou partie du nom), `Day` (nullable), `MaximumCount` (1 000 au plus) |
| 503 | `InstrumentSearchResult` | réponse | `Instruments` (liste : `InstrumentId`, symbole, nom), `TotalCount` (trouvés en tout) |
| 510 | `ImportInstruments` | commande | `ImportId` (`Guid`, choisi par l'émetteur), `Request` (symbole ou famille : `EQ:AAPL.US`, `FUT:ES`, `OPT:SPXW`), `Source` (nullable s'il n'y a qu'un fournisseur) |
| 511 | `InstrumentImportFinished` | événement | `ImportId`, `Request`, `Outcome` (`Succeeded`, `SomeRefused`, `ProviderFailed`, `Interrupted`, `Failed`), `Reason` (nullable), nombres d'instruments importés, complétés, déjà connus et refusés, `Refused` (les 100 premiers, avec leur raison), `Warnings` |
| 520 | `UpdateCorporateActions` | commande | `UpdateId` (`Guid`, choisi par l'émetteur), `Symbol`, `SymbolDay` (nullable, aujourd'hui par défaut), `Source` (nullable s'il n'y a qu'un fournisseur), `OnlyIfOutdated` (vrai : ne rien demander si la source a répondu depuis moins d'un jour) |
| 521 | `CorporateActionsUpdated` | événement | `UpdateId` (ou le `LoadId` du chargement), `Instrument`, `Symbol` (le dernier), `Outcome` (`Succeeded`, `UpToDate`, `ProviderFailed`, `Interrupted`, `Failed`), `Reason` (nullable), nombres d'OST ajoutées, corrigées et retirées, `Warnings` |

Sujets (`ReferenceTopics`) : `reference.resolve`, `reference.search`, `reference.import`, et `reference.import.<ImportId>.finished` pour la fin d'un import. Un écran qui affiche le référentiel s'abonne à `reference.import.*.finished`. Pour les splits et dividendes : `reference.actions`, et `reference.actions.<UpdateId>.updated` pour la fin d'une mise à jour.

Un import se déroule comme un chargement (§11) : l'émetteur s'abonne à la fin, envoie la commande, reçoit aussitôt l'acquittement ou le refus (demande mal écrite, fournisseur absent, identifiant déjà en cours, Host en arrêt), puis la fin. Un chargement d'historique n'importe jamais un instrument de lui-même : un symbole inconnu est refusé (décision du 22/12/2026).

Une mise à jour des splits et dividendes (`UpdateCorporateActions`) se déroule de même. Elle est refusée d'emblée pour un instrument qui n'est ni une action ni un ETF, ou qui n'a pas de code chez la source. Le Host suit le même traitement pour la commande et pour un chargement d'historique (`CorporateActionUpdateRunner`).

---

## 13. Backtests (plage 200–299)

Un processus demande un backtest au Host, qui l'exécute dans un Worker (`BacktestService`). Les résultats sont des fichiers du dossier de données (`runs/<BacktestId>/`) et ne passent pas sur le bus.

| Id | Message | Genre | Contenu |
|---|---|---|---|
| 200 | `RunBacktest` | commande | `BacktestId` (`Guid`, choisi par l'émetteur, aussi le nom du dossier), `Request` (texte JSON : [06-backtest.md](06-backtest.md) §2) |
| 201 | `StopBacktest` | commande | `BacktestId` |
| 202 | `BacktestStarted` | événement | `BacktestId` |
| 203 | `BacktestProgressed` | événement | `BacktestId`, `Day` (jour simulé), `Fraction` (de 0 à 1) |
| 204 | `BacktestFinished` | événement | `BacktestId`, `Outcome` (`Succeeded`, `Refused`, `HistoryMissing`, `Stopped`, `Failed`), `Problems` (textes), `Missing` (jours à charger, avec les champs de `LoadHistory`), `Summary` (nullable : valeur finale, résultat, rendement, Sharpe, plus forte baisse, positions soldées, jours mal valorisés) |

Sujets (`BacktestTopics`) : `backtest.run`, `backtest.stop`, puis `backtest.run.<BacktestId>.started`, `.progress` et `.finished`. Un écran qui suit tous les backtests s'abonne à `backtest.run.*.*`.

1. L'émetteur s'abonne, puis envoie la commande. Le Host répond aussitôt : acceptée, ou refusée si la demande est illisible, l'identifiant vide ou déjà en cours, ou le Host en arrêt.
2. `BacktestStarted` est publié quand un Worker est libre ; les backtests en trop attendent leur tour. La progression est publiée au plus quatre fois par seconde ; un backtest court n'en publie pas.
3. `BacktestFinished` clôt toujours le backtest, même si le Worker plante ou si le Host s'arrête (`Stopped`). Le contenu de la demande (instruments, réglages, historique) est contrôlé par le Worker : ses problèmes arrivent donc ici, avec `Refused` ou `HistoryMissing`.

**Le Worker n'est pas sur le bus** (décision du 23/12/2026). Le Host lui écrit une ligne JSON sur son entrée standard (`BacktestJob`) et lit sa sortie standard, une ligne JSON par message (`BacktestWorkerOutput`), qu'il publie. Fermer l'entrée demande l'arrêt : le Worker s'arrête donc aussi si le Host disparaît. Il est tué s'il tourne encore 5 s plus tard. La commande `run-backtest` fonctionne ainsi sans bus.

---

## 14. À venir

Rien de prévu sur le bus pour J1. La latence de 10 µs au p99 à terme est inscrite en dette technique ([02-architecture.md](02-architecture.md) §18, `DT-01`). Le client Python du bus viendra avec J2 (ADR-019).
