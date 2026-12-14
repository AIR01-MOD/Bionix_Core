# Préparation de la page Workshop

- `WORKSHOP_PAGE.html` : aperçu visuel local avec les sprites du mod, les quatre captures et les explications.
- `WORKSHOP_PAGE.md` : même contenu en Markdown, facile à corriger.
- `STEAM_DESCRIPTION.txt` : version BBCode de la page détaillée, avec titres et séparateurs compatibles avec Steam.
- `STEAM_DESCRIPTION_IMAGES_TEMPLATE.txt` : même description avec quatre emplacements `[img]`. Remplacez chaque `URL_DIRECTE_IMAGE_...` par une adresse publique directe de l'image avant de la coller sur Steam.
- `STEAM_DESCRIPTION_IMAGES.txt` : description avec les quatre liens directs vers les images publiées sur GitHub, prête à coller dans le Workshop.
- `BioniXe-cover.png` : couverture du Workshop en 1200 × 676, sous 2 Mo.
- `../About/Preview.png` : nouvelle miniature principale en 640 × 360 (moins de 1 Mo), déjà installée. L'ancienne est sauvegardée dans `../ArtSource/Preview-before-BioniXe-cover.png`. Pour actualiser la miniature en ligne, envoyez une mise à jour du mod depuis RimWorld.
- `workbench-menu.png`, `operation-menu.png`, `module-upgrades.png`, `nichrome-bar.png` : les quatre captures à publier dans cet ordre dans la galerie Steam.
- `section-workbench.png`, `section-operation.png`, `section-modules.png`, `section-nichrome.png` : les quatre images composées pour la description ; chacune est sous 2 Mo.
- `assets/` : copies des sprites du mod utilisés par l'aperçu local. Les noms des ingrédients vanilla figurent en texte ; leurs icônes apparaissent dans les captures du jeu.

Pour modifier la fiche déjà publiée : ouvrez votre page Workshop, choisissez **Edit title & description** dans les commandes de l'auteur, collez `STEAM_DESCRIPTION.txt`, puis enregistrez. Choisissez ensuite **Add/edit images & videos** pour envoyer `BioniXe-cover.png` et les quatre captures. Steam ne peut pas afficher le HTML/CSS ni les chemins d'images locaux de l'aperçu ; la galerie et le BBCode reproduisent donc sa structure sans ses blocs stylisés.

Pour insérer les images dans le texte, collez `STEAM_DESCRIPTION_IMAGES.txt` dans **Edit title & description**, puis vérifiez le rendu public. Les images sont hébergées dans le dépôt public `AIR01-MOD/Bionix_Core` sur GitHub. Les images de la galerie restent une solution si Steam refuse les liens `[img]`.
