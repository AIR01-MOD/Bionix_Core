# BioniXe Core

![Visuel du mod BioniXe Core](BioniXe-cover.png)

**Fabriquez vos propres implants. Choisissez leurs modules. Gérez leur énergie et leur Nichrome.**

BioniXe Core ajoute des implants bioniques personnalisables. Équipez-les de modules améliorables, gérez leur énergie et fournissez-leur du **Nichrome**, la ressource essentielle du mod.

## Les BioniXe

Chaque pièce s'installe sur une partie du corps et possède des emplacements pour modules. Les petites pièces, comme les yeux ou les oreilles, ont **3 emplacements** ; les grandes, comme les bras, les jambes, le cœur ou l'interface cérébrale, en ont **5**. Les petites pièces vanilla commencent avec **1 emplacement ouvert**, les grandes avec **2**. Les autres s'ouvrent en dépensant des ressources.

À sa création, un emplacement peut recevoir une **rareté** qui améliore les performances du module installé. Si vous placez plusieurs exemplaires d'un même module dans une pièce, chacun consomme davantage d'énergie : **×2 pour deux exemplaires, ×3 pour trois**, selon le réglage par défaut. Cette pénalité est configurable.

---

## BioniXe workbench

| Sprite | Construction | Fonctions |
| --- | --- | --- |
| <img src="assets/BionixWorkbench_south.png" alt="Établi BioniXe" width="230"> | 1 composant avancé · 60 plasteel · <img src="assets/NichromeRaw.png" alt="Nichrome brut" width="24"> 100 Nichrome brut | Fabriquer les BioniXe ; installer ou retirer leurs modules ; débloquer des emplacements ; raffiner le Nichrome ; préparer les capsules. |

**Recettes principales :** grande pièce BioniXe = 3 composants avancés + 10 plasteel + 2 Nichrome purs ; petite pièce = 2 composants avancés + 5 plasteel + 1 Nichrome pur. L'Energy core se fabrique avec 20 acier et 6 composants. Les coûts des pièces générées pour d'autres races suivent les réglages de recette du mod.

![Menu de la BioniXe workbench : implants, modules et emplacements](workbench-menu.png)

**Dans ce menu :** les implants disponibles sur la carte sont **à gauche** et les modules disponibles **à droite**. Le centre montre les emplacements de la pièce sélectionnée, les statistiques totales prévues et sa consommation de NiXe Energy. Les emplacements rares sont colorés : survolez-les pour lire leur bonus. Un emplacement fermé sélectionné apparaît en orange et les ressources nécessaires à son ouverture s'affichent en dessous. Les sites d'installation indiquent où la pièce peut être posée. Les changements sont préparés puis confirmés ; une tâche mise en attente peut être annulée.

---

## BioniXe operation table

| Sprite | Construction | Fonctions |
| --- | --- | --- |
| <img src="assets/BionixOperationTable_south.png" alt="Table d'opération BioniXe" width="105"> | 5 composants · <img src="assets/NichromeRefined.png" alt="Nichrome pur" width="24"> 2 Nichrome purs | Planifier la pose ou le retrait des BioniXe et modifier les modules des pièces déjà installées. La pose par le menu médical habituel reste possible. Les ingrédients consommés sont restitués si une opération BioniXe échoue. |

![Menu de la table d'opération : colon, implants et énergie](operation-menu.png)

En haut, choisissez le colon. La barre à sa droite compare la **consommation NiXe Energy** de ses implants à sa **capacité maximale**. La liste de gauche permet de passer des implants disponibles aux implants déjà installés. Au centre, vérifiez les emplacements et les statistiques avant de planifier l'opération ; les modules disponibles figurent à droite. Les opérations sont effectuées par les médecins du jeu.

---

## BioniXe module workbench

| Sprite | Construction | Fonctions |
| --- | --- | --- |
| <img src="assets/BionixModuleWorkbench_south.png" alt="Établi de modules BioniXe" width="180"> | 1 composant avancé · 40 plasteel · <img src="assets/NichromeRefined.png" alt="Nichrome pur" width="24"> 5 Nichrome purs | Fabriquer des modules Mk.1 et améliorer ceux qui existent. Un module de base coûte 1 Nichrome pur et 10 acier. |

La plupart des modules atteignent **Mk.5** par défaut ; certains ont un plafond différent, par exemple **Performance Mk.4** et **Battery Mk.10**. Les ressources d'amélioration progressent par trois étapes : acier, composants avancés et plasteel, puis pièces de module archotech et or.

![Menu d'amélioration des modules : niveau Mk, effets et ingrédients](module-upgrades.png)

La colonne de gauche liste les modules disponibles. Choisissez le niveau Mk souhaité pour afficher les **statistiques après amélioration**, les pièces compatibles et les matériaux nécessaires. Vous pouvez mettre une série d'améliorations en attente et laisser le bill se répéter.

---

## Nichrome

| Produit | Recette | Effet à l'ingestion |
| --- | --- | --- |
| <img src="assets/NichromeRaw.png" alt="Nichrome brut" width="42"> **Nichrome brut** | Minerai extrait de la carte | Restaure **100 Nichrome**. Pendant un jour, rapproche les deux seuils de 20 points et augmente le risque de Nichrome Psycho. Risque de dépendance élevé. |
| <img src="assets/NichromeRefined.png" alt="Nichrome pur" width="42"> **Nichrome pur** | 12 Nichrome bruts + 1 argent → 1 | Composant principal du mod. Restaure **50 Nichrome**. |
| <img src="assets/NichromeCut.png" alt="Capsule coupée" width="42"> **Capsule coupée** | 5 Nichrome bruts + 5 acier → 5 capsules | Restaure **10 Nichrome**. Pendant un jour, rapproche les seuils de 10 points. |
| <img src="assets/NichromeCapsule.png" alt="Capsule normale" width="42"> **Capsule normale** | 10 Nichrome bruts → 5 capsules | Restaure **10 Nichrome**, sans autre effet temporaire. |
| <img src="assets/NichromePure.png" alt="Capsule pure" width="42"> **Capsule pure** | 1 Nichrome pur + 5 plasteel → 5 capsules | Restaure **10 Nichrome** et donne **+10 % de performance** à tous les BioniXe et modules installés pendant un jour. |

Tous ces produits peuvent provoquer une dépendance ; le brut présente le risque le plus élevé. Leur restauration de Nichrome s'additionne, mais **le dernier produit consommé remplace l'effet temporaire précédent**. Le colon peut prendre plusieurs capsules pour atteindre sa réserve cible.

![Barres Nichrome et Energy du colon](nichrome-bar.png)

La barre de Nichrome se divise en trois zones : **gris** sous le seuil bas, **bleu** entre les seuils, **orange** au-dessus du seuil haut. Par défaut, sous **30 %**, les performances sont réduites de **40 %** ; à **0**, de **80 %**. À partir de **70 %**, elles augmentent de **20 %**, mais le risque de Nichrome Psycho apparaît. Le petit bouton à droite de la barre permet de choisir les produits autorisés pour l'approvisionnement automatique. La réserve cible se règle en déplaçant son marqueur. Le Nichrome ne remonte pas naturellement.

## Personnalisation et compatibilité

### Personnalisation

**BioniXe :** réglez jusqu'à **10 emplacements** par pièce, le nombre ouvert au départ, la consommation d'énergie de base, les raretés des emplacements et leurs probabilités.

**Modules :** modifiez leurs statistiques, leurs valeurs et leur consommation par Mk, leur niveau maximal (jusqu'à **Mk.10**), les pièces compatibles et la possibilité d'en installer plusieurs dans une même pièce. Vous pouvez créer jusqu'à **32 modules personnalisés fabricables**.

**Nichrome :** activez ou désactivez la mécanique, réglez la consommation, les seuils, les bonus, la crise et ses conséquences. Les autres options se trouvent dans les onglets Général et Extensions.

<br><br>

### Compatibilité

**Nice Bill Tab :** intégration facultative qui améliore la lecture des recettes et des informations sur les BioniXe et modules ; recommandée.

**Humanoid Alien Races :** si un mod de race ajoute un bionique pour une nouvelle partie du corps, BioniXe essaie de créer une pièce adaptée. Avec le mode unifié, activé par défaut, des sites d'installation portant le même nom, comme *tail*, peuvent partager un seul BioniXe utilisable sur plusieurs races. La détection est automatique et ne garantit pas tous les mods de race. Les bioniques dont l'objet correspond à **deux sites d'installation** sont ignorés, notamment pour éviter le problème rencontré avec l'Anty Reinforced Exoskeleton d'Anty the War Ant Race.

**Prochaine mise à jour prévue :** Combat Extended.

## Retours et crédits

Un bug ou un problème de compatibilité ? **Laissez un commentaire** en indiquant la version du jeu, la liste des mods concernés et, si possible, un extrait du journal d'erreurs.

**Auteur : Air01.** Ce mod a été développé avec l'aide d'outils d'intelligence artificielle.
