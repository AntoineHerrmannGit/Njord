# Njord — Point sur les stratégies et reprise

| | |
|---|---|
| **Objet** | Où en est l'écriture de stratégies, ce qu'il faut savoir, trancher, corriger et relire avant l'étape 14 |
| **Date** | 23/12/2026, `main` au commit `b194074` |
| **Références** | [07-strategies.md](07-strategies.md) (guide), [02-architecture.md](02-architecture.md) §10, [06-backtest.md](06-backtest.md) |

Niveau de preuve : **essayé** (constaté en lançant du code), **lu** (constaté dans le code, pas essayé).

## 1. L'essentiel

- **L'étape 13 est finie et mergée.** On sait écrire, composer, compiler, recharger, versionner et vérifier une stratégie.
- **Une stratégie ne tourne pas encore dans le moteur de backtest.** Elle n'a été jouée que dans des sessions de test simplifiées. C'est l'étape 14.
- **Un défaut à corriger en premier** : les briques et le moteur ne traitent pas un split de la même façon (`C1`). Un ordre d'entrée ou de sortie qui attend l'ouverture serait perdu.
- **Trois décisions bloquent l'étape 14** : comment désigner une stratégie (`T1`), que conserver avec un résultat (`T2`), comment donner le dossier `data/` (`T3`).
- **Le risque le plus trompeur pour les résultats** : rien n'empêche une stratégie sur plusieurs titres d'investir bien plus que le portefeuille (`T4`).

| Lot | Contenu | PR |
|---|---|---|
| 13a | Contrat `Strategy` : événements, ordres, paramètres | #49 |
| 13b | 18 indicateurs, mis à jour à coût constant | #50 |
| 13c | Briques et `ComposedStrategy` | #51 |
| 13d | Compilation à chaud | #52 |
| 13e | Bibliothèque, versions, `check-strategies`, exemples | #53 |

## 2. Points cruciaux à garder en tête

1. **Une stratégie a tous les droits de Njord sur la machine.** Fichiers, réseau et threads sont permis (décision du 23/12/2026). Ne compiler que du code de confiance ; la compilation exécute déjà son constructeur.
2. **La reproductibilité dépend de l'auteur.** Seule l'horloge du système est refusée. Le hasard sans graine, les dates de fichiers et le réseau passent sans avertissement (`T5`).
3. **La version couvre le code, `data/` et tout `common`.** Elle ne couvre ni les valeurs des paramètres, ni la version de Njord, notées à côté. Elle identifie le code sans le conserver.
4. **Modifier `common` change la version de toutes les stratégies.**
5. **Les prix ne sont jamais ajustés.** Les indicateurs suivis par `Follow` sont recalés lors d'un split ; les calculs faits à la main ne le sont pas.
6. **Les briques décident à la fin d'une barre et entrent au marché** : l'exécution se fait donc sur la donnée suivante. Stop et objectif attendent dans le marché.
7. **Un champ `static` est partagé entre les sessions** d'une même version : à éviter.
8. **Njord ne peut pas être livré en un seul fichier exécutable** : le compilateur lit les assemblies sur le disque.

## 3. À trancher

Par ordre d'urgence. Chaque recommandation est une proposition, pas une décision prise.

### Avant de commencer l'étape 14

| Id | Question | Recommandation |
|---|---|---|
| **T1** | **Désigner une stratégie** dans une demande de backtest. Aujourd'hui, `agent` nomme un agent livré (`buy-and-hold`). Un dossier peut contenir plusieurs classes. | Un champ `strategy` avec le nom du dossier ; la classe seulement s'il y en a plusieurs ; une version facultative, qui fait refuser le backtest si le code a changé. |
| **T2** | **Que conserver avec un résultat ?** L'empreinte seule ne permet pas de retrouver le code. | Copier les sources dans `runs/<id>/`, avec la version et toutes les valeurs des paramètres, défauts compris. Pour `data/`, qui peut être gros : la liste des fichiers et leur empreinte, sans copie. |
| **T3** | **Donner `data/` à la stratégie.** Elle n'en connaît pas le chemin, et un fichier peut changer pendant le backtest. | Donner le chemin par le contexte, puis recalculer la version à la fin et signaler le résultat si elle a changé. Une copie figée serait plus sûre, mais lente avec de gros fichiers. |

### Pendant l'étape 14

| Id | Question | Recommandation |
|---|---|---|
| **T4** | **Limiter ce qui est investi.** Les tailles se calculent par instrument, sur la valeur totale : dix entrées à 100 % donnent 1 000 % du portefeuille. Le moteur ne contrôle pas les fonds, et n'applique ni intérêts ni marge (lu). | Une exposition brute maximale dans la demande, 100 % par défaut, avec refus motivé de l'ordre. Le contrôle irait dans le module de risque, pour servir aussi au live. |
| **T5** | **Hasard et autres sources non reproductibles** : `Random.Shared`, `Guid.NewGuid`, dates de fichiers sont acceptés sans un mot (essayé). | Un avertissement, pas une interdiction, et une graine fournie par la session. |
| **T6** | **Instruments seulement observés.** `Compose` est appelée pour tous les instruments. Or une paire de change doit être dans la session pour convertir une devise, et un indice peut servir de filtre : les briques les négocieraient aussi. Un indice sans règles de négociation ferait échouer la session au calcul de la taille (lu). | Distinguer « négocié » et « observé » dans la demande ; ne composer que les instruments négociés. |
| **T7** | **Une stratégie échoue en cours de backtest.** Rien n'est conservé. | Garder le journal jusqu'à l'erreur, avec un état « échoué », pour comprendre. |
| **T8** | **Où vont les messages `Log` et `Warn` ?** Aucun fichier n'est prévu dans `runs/`. | Un fichier à part, avec la date simulée, limité en taille. |

### Plus tard

| Id | Question | Quand |
|---|---|---|
| T9 | Ordres ouverts quand une stratégie échoue en live (`Q6` de l'architecture) | Live |
| T10 | Stop et objectif liés chez le courtier (OCO) : sans lien, les deux pourraient être exécutés | Live |
| T11 | Sauvegarde de l'état pour reprendre après un arrêt | Live |
| T12 | Spin-off : stop, objectif et indicateurs ne sont pas recalés, l'utilisateur est seulement averti | Selon besoin |

## 4. À corriger

| Id | Gravité | Défaut | Preuve | Correction proposée |
|---|---|---|---|---|
| **C1** | **Haute** | **Split.** Le moteur annule tous les ordres ouverts du titre (`CorporateActionProcessor`), alors que les briques supposent qu'il n'y touche pas. Conséquence : une entrée ou une sortie qui attend l'ouverture est perdue, sans être renvoyée. Si le signal est un croisement, il ne revient pas. Le stop et l'objectif devraient être replacés, car le moteur répond « ordre terminé » au lieu d'échouer ; reste à le prouver avec le vrai moteur. | Essayé : session de test rendue conforme au moteur, l'entrée en attente disparaît | Renvoyer l'ordre recalé après le split ; aligner `BrickSession` et `PaperSession` sur le moteur ; corriger la phrase fausse de l'architecture §10.1 (« le moteur ne modifie jamais un ordre en attente ») et le guide §6 |
| **C2** | Moyenne | **Erreur sans son emplacement.** Le Worker ne transmet que le type et le message : le fichier et la ligne, pourtant disponibles, sont perdus. | Lu | Ajouter l'emplacement dans le code de la stratégie |
| **C3** | Moyenne | **`CheckParameters` qui lève une exception** : elle n'est pas traitée comme un problème de paramètre, et `check-strategies` ne la voit pas. | Essayé | La transformer en problème, comme pour le constructeur |
| **C4** | Moyenne | **`check-strategies` ne vérifie pas la cohérence des valeurs par défaut** : une moyenne rapide de 50 et lente de 20 est dite « correcte ». | Essayé | Créer la stratégie avec ses défauts quand aucun paramètre n'est obligatoire |
| **C5** | Faible | **Stratégie complète dans `common`** : elle apparaît dans tous les dossiers, sans avertissement. | Essayé | Un avertissement à la vérification |
| **C6** | Faible | **Sous Linux, deux fichiers `A.cs` et `a.cs`** arrêtent la commande par une exception. | Lu | Un message clair |

**Manques attendus, à combler par l'étape 14** (ce ne sont pas des défauts) :

- `ITradingAgent` n'a pas d'événement de fin : `OnStopped` doit être appelée dans tous les cas, erreur et arrêt compris.
- Le Worker ne sait ni compiler ni lire la bibliothèque, et ne reçoit pas `StrategiesFolder`.
- Le manifeste d'un backtest n'a pas de champ pour la version de la stratégie, et ne note que les paramètres donnés, pas les défauts.
- Le roll des futures garde un état : un seul `FutureRoller` par calendrier de roll et par session.

**À surveiller pour le live** : la stratégie tourne dans le processus Live. Une boucle infinie, ou un ordre renvoyé sans fin à chaque refus, ne s'intercepte pas comme une exception. Les briques et leurs messages allouent aussi de la mémoire, ce que la règle du chemin critique interdit. À mesurer avant de choisir.

## 5. À relire

La relecture humaine du code généré est une règle du projet. Dans l'ordre d'importance :

| Priorité | Fichier | Quoi vérifier |
|---|---|---|
| 1 | `src/Modules/Njord.Strategies/Bricks/Trading/BrickTrader.cs` | Qui envoie quoi et quand : entrée, sortie, retournement, attente d'un ordre |
| 1 | `src/Modules/Njord.Strategies/Bricks/Trading/PositionProtection.cs`, `RestingOrder.cs` | Prix du stop et de l'objectif, quantité après une exécution partielle |
| 1 | `src/Modules/Njord.Strategies/Bricks/Sizes/RiskFraction.cs` | La formule de taille |
| 2 | `src/Modules/Njord.Strategies/Library/StrategyLibrary.cs` | Ce qui entre dans une version, ce qui est ignoré |
| 2 | `src/Modules/Njord.Strategies/Running/StrategyRunner.cs`, `TurnCheckedContext.cs` | L'ordre des événements, et le refus d'agir en dehors |
| 2 | `src/Infrastructure/Njord.Scripting/SystemClockFinder.cs` | La liste de ce qui est refusé |
| 3 | `src/Modules/Njord.Analytics/Indicators/` | Les conventions de calcul, celles que tu attends |
| 3 | `examples/strategies/` | Le style : est-ce ainsi que tu veux écrire tes stratégies ? |

**Choix faits sans te poser la question**, à confirmer ou à changer :

- Risque et capital comptés par instrument, position plafonnée à 100 % du portefeuille par défaut.
- Deux signaux contraires à la même barre : rien ne se passe. Un filtre bloque aussi un retournement.
- Un ordre dure la journée par défaut ; stop et objectif durent jusqu'à annulation.
- `Stopwatch` et `Environment.TickCount` sont permis.
- C# 14 est figé pour les stratégies.
- Les fins de ligne du code ne changent pas la version.

## 6. Ce qui n'a pas été vérifié

- Aucune stratégie ni brique n'a tourné sur ton historique réel, ni dans le vrai moteur.
- Les briques ne sont testées que sur des actions en une seule devise dans les tests métier ; futures, options et change restent à essayer.
- La vitesse d'une stratégie complète n'est pas mesurée. Seuls les indicateurs le sont.
- Linux n'est vérifié que par la CI.
- Hors stratégies : quatre tests du bus sont instables (`DT-02`), et les jours fériés du NYSE de 2010 à 2025 sont calculés, sans comparaison avec une liste officielle.

## 7. Proposition pour l'étape 14

À valider avant tout code. Une PR par lot.

| Lot | Contenu | Dépend de |
|---|---|---|
| **14a** | Corriger `C1` à `C6` | — |
| **14b** | Brancher `StrategyRunner` sur `ITradingAgent` : contexte, fin de session, roll, messages. Rejouer dans le vrai moteur tous les cas des briques, dont le split | T6, T8 |
| **14c** | Demande de backtest, compilation dans le Worker, dossier `data/`, version et code conservés avec le résultat | T1, T2, T3, T7 |
| **14d** | Limite d'exposition et sources non reproductibles | T4, T5 |
| **14e** | Essai complet : les trois exemples sur ton historique réel, comparés à `buy-and-hold`, avec deux lancements identiques (`BT-08`) | 14b à 14d |

La compilation se ferait dans le Worker et non dans le Host : le constructeur d'une stratégie s'exécute à la compilation, et un plantage n'y emporte que ce backtest.

## 8. Pour reprendre

1. Répondre à `T1`, `T2`, `T3` : « d'accord avec les recommandations » suffit.
2. Valider ou modifier le découpage de l'étape 14.
3. Commencer par la 14a, qui ne dépend d'aucune décision.
