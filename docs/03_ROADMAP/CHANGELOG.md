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