# MyVidLib - Changelog

Format proposé : une ligne par modification validée, avec date, milestone/mission, résumé, fichiers concernés.

## Historique

### 2026-12-03 - M1.2 - Gestion des dossiers sources

- Ajout du nom d'affichage obligatoire des `MediaRoot`.
- Ajout des opérations d'ajout, modification, activation, désactivation, retrait et vérification de disponibilité.
- Ajout de la persistance EF Core/SQLite et correction de l'index sur `AvailabilityStatus`.
- Le retrait dissocie les `MediaFile` de leur racine avec une clé étrangère nullable `SET NULL`; aucune donnée média ou fichier physique n'est supprimé.
- Ajout de l'interface WPF de gestion des sources et de tests Application/Infrastructure ciblés.
- Correction post-audit : vérification hors thread UI avec timeout de 5 secondes, annulation propagée et diagnostics de disponibilité.
- Ajout d'une clé normalisée persistante et d'un index unique SQLite pour sécuriser les créations concurrentes.
- Sécurisation des sondes réseau : quatre emplacements simultanés au maximum, cooldown après timeout, prévention des sondes doublonnées par source.
- Règle conservatrice mixte Insensitive/Sensitive : toute paire contenant une source Insensitive compare les chemins sans casse.

### 2026-12-03 - M1.3 - Scan récursif des médias

- Ajout du scan manuel récursif des formats vidéo pris en charge, sans suivre les liens symboliques ni autres points de réanalyse.
- Persistance de l'historique, de la progression par répertoire, des erreurs et des compteurs de fichiers ajoutés, modifiés et manquants.
- Ajout de la réconciliation conservatrice des absences : seules les portées complètement énumérées contribuent au seuil de trois scans et 24 heures.
- Ajout des commandes WPF de scan, d'annulation et de consultation de l'historique récent.
- L'historique de scan est conservé si sa racine est supprimée (\`MediaRootId\` devient \`null\`).
- Ajout de tests d'intégration pour la récursion, les changements, les absences, les scans incomplets, l'annulation et la suppression de racine.