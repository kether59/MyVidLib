# MyVidLib - État du projet

## Informations générales

- Projet : MyVidLib
- Statut : M1.5 en revue corrective; M1.4 reste en attente de validation du propriétaire
- Milestone actuel : M1
- Mission courante : M1.5 - Analyse technique des médias
- Dernière mission validée : M1.3 - Scan récursif des médias

## Missions

| Mission | Statut | comment |
|---|---|---|
| M0.1 Initialisation du dépôt | fait | https://github.com/kether59/MyVidLib |
| M0.2 Création de la solution | fait |
| M0.3 Configuration des projets | fait |
| M0.4 Première compilation | fait |
| M0.5 Mise en place des tests | fait |
| M1.1 Modèle de données | fait |
| M1.2 Gestion des dossiers sources | fait |
| M1.3 Scan récursif des médias | fait |
| M1.4 Identification locale et revue des propositions | en cours |
| M1.5 Analyse technique des médias | implémentation corrigée; revue finale et prérequis de distribution en attente |

Les missions M1.5 à M8 restent non commencées.

## Fonctionnalités validées

- M1.2 : gestion WPF des sources, persistance SQLite et vérification de disponibilité.
- M1.3 : scan récursif manuel, suivi de progression et annulation, historique persistant, détection des changements et réconciliation prudente des absences.

## M1.4 en cours

Identification locale à partir des noms et dossiers, propositions persistées, revue et résolution explicites. Aucune association ou œuvre n'est créée par le parsing; les doublons de fichiers non identifiés sont reportés. Tests Domain, Application et Infrastructure réussis; build WPF réussi. L'interface WPF n'a pas encore été vérifiée au runtime. Ne pas marquer M1.4 terminée avant revue et validation du propriétaire.

Correctif de revue M1.4 : le titre d'épisode reste absent si le nom de fichier ne le fournit pas; les titres de série et d'épisode sont séparés. Les dossiers `Season N` et `Saison N` sont reconnus, et une saison inconnue utilise le type technique `Unknown`. Les propositions corrigées restent `NeedsReview` jusqu'à une association ou une création explicitement demandée. La migration M1.4 conserve les anciennes associations dans `MediaFileAssignments` avant de retirer `MediaFiles.MediaWorkId`, avec une vérification qui fait échouer la migration si une association active correspondante n'a pas été conservée.

## M1.5 en revue corrective

L'implémentation de l'analyse FFprobe, de la persistance atomique, de la concurrence bornée, de la réanalyse/reprise et de la fenêtre WPF dédiée est présente et couverte par les tests. La migration de consolidation des débits de flux est ajoutée et `dotnet ef migrations has-pending-model-changes` ne détecte pas de changement de modèle en attente.

La suite solution passe (109 tests) et la publication Windows x64 avec runtime partagé est réussie. Le démarrage WPF n'a pas été lancé, car il exécuterait automatiquement une migration sur la base de l'utilisateur courant. Aucune distribution FFprobe précise n'a été validée juridiquement ou sélectionnée : aucun binaire n'est embarqué, et les analyses réelles MP4/MKV restent donc bloquées. Ne pas déclarer M1.5 validée avant la revue du commit et la décision sur les obligations de distribution FFprobe. Ne pas commencer M1.6.

## Architecture actuelle

Clean Architecture. La gestion des sources et le scan récursif sont implémentés dans Domain, Application, Infrastructure et WPF.

## Décisions techniques validées

Seules les technologies déclarées dans les documents fondateurs sont validées :
C# 14, .NET 10 LTS, WPF, MVVM, ASP.NET Core envisagé, SQLite, EF Core, FFmpeg/FFprobe, LibVLCSharp et xUnit.

Les choix du dossier Architecture sont proposés, pas validés.

## Problèmes connus

Les builds signalent des avis NU1902/NU1903 sur des dépendances NuGet préexistantes ; ils n'empêchent ni la compilation ni les tests.

## Dernière validation

- Compilation solution : réussie, avec avertissements NuGet
- Tests Domain : 11 réussis
- Tests Application : 13 réussis
- Tests Infrastructure : 84 réussis
- Tests solution : 109 réussis
- Migrations EF Core : aucun changement de modèle en attente
- Publication Windows x64 (.NET shared runtime) : réussie, sans FFprobe embarqué
- Démarrage WPF et analyse réelle MP4/MKV : non vérifiés
- Date : 2026-12-05

## Prochaine mission

Terminer la revue de M1.5, obtenir la validation explicite de M1.4 par le propriétaire et traiter les obligations de distribution du binaire avant toute publication.

## Consignes de reprise

- Lire les documents fondateurs et les documents concernés.
- Ne pas annoncer une mission réalisée sans compilation/tests.
- Ne pas commencer M0 tant que les décisions bloquantes ne sont pas tranchées.