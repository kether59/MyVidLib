# MyVidLib - État du projet

## Informations générales

- Projet : MyVidLib
- Statut : M1.4 en cours d'implémentation; validation du propriétaire en attente
- Milestone actuel : M1
- Mission courante : M1.4 - Identification locale et revue des propositions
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

Les missions M1.5 à M8 restent non commencées.

## Fonctionnalités validées

- M1.2 : gestion WPF des sources, persistance SQLite et vérification de disponibilité.
- M1.3 : scan récursif manuel, suivi de progression et annulation, historique persistant, détection des changements et réconciliation prudente des absences.

## M1.4 en cours

Identification locale à partir des noms et dossiers, propositions persistées, revue et résolution explicites. Aucune association ou œuvre n'est créée par le parsing; les doublons de fichiers non identifiés sont reportés. Tests Domain, Application et Infrastructure réussis; build WPF réussi. L'interface WPF n'a pas encore été vérifiée au runtime. Ne pas marquer M1.4 terminée avant revue et validation du propriétaire.

Correctif de revue M1.4 : le titre d'épisode reste absent si le nom de fichier ne le fournit pas; les titres de série et d'épisode sont séparés. Les dossiers `Season N` et `Saison N` sont reconnus, et une saison inconnue utilise le type technique `Unknown`. Les propositions corrigées restent `NeedsReview` jusqu'à une association ou une création explicitement demandée. La migration M1.4 conserve les anciennes associations dans `MediaFileAssignments` avant de retirer `MediaFiles.MediaWorkId`, avec une vérification qui fait échouer la migration si une association active correspondante n'a pas été conservée.

## Architecture actuelle

Clean Architecture. La gestion des sources et le scan récursif sont implémentés dans Domain, Application, Infrastructure et WPF.

## Décisions techniques validées

Seules les technologies déclarées dans les documents fondateurs sont validées :
C# 14, .NET 10 LTS, WPF, MVVM, ASP.NET Core envisagé, SQLite, EF Core, FFmpeg/FFprobe, LibVLCSharp et xUnit.

Les choix du dossier Architecture sont proposés, pas validés.

## Problèmes connus

Les builds signalent des avis NU1902/NU1903 sur des dépendances NuGet préexistantes ; ils n'empêchent ni la compilation ni les tests.

## Dernière validation

- Compilation WPF : réussie
- Tests Domain : 11 réussis
- Tests Application : 13 réussis
- Tests Infrastructure : 56 réussis
- Migrations EF Core : aucun changement de modèle en attente
- Démarrage WPF : non vérifié pour M1.4
- Date : 2026-12-04

## Prochaine mission

Revue et validation explicite de M1.4 par le propriétaire.

## Consignes de reprise

- Lire les documents fondateurs et les documents concernés.
- Ne pas annoncer une mission réalisée sans compilation/tests.
- Ne pas commencer M0 tant que les décisions bloquantes ne sont pas tranchées.