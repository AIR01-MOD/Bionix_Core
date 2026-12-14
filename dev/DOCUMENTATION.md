# BioniXe — Modular Bionics — guide du joueur

BioniXe — Modular Bionics est un mod pour **RimWorld 1.7** créé par **Air01**. Il ajoute des implants modulaires, un Energy core, des modules améliorables et une ressource d'entretien, le Nichrome. Le projet de recherche **BioniXe replacements** coûte 2 000 points et demande d'abord la recherche vanilla **Bionics**.

## Commencer une partie

1. Rechercher **BioniXe replacements**.
2. Construire la **BioniXe workbench**, la **Module station** et la **Operation table**.
3. Extraire du Nichrome compacté, raffiner du Nichrome pur, fabriquer les pièces BioniXe et leurs modules.
4. Installer un **Energy core** et les implants souhaités. La table d'opération permet de préparer les opérations et de visualiser les modules, les emplacements et l'énergie prévue.
5. Fournir du Nichrome au colon pour entretenir ses implants.

## BioniXe, emplacements et énergie

Chaque pièce BioniXe possède des emplacements de modules, dont une partie est déverrouillée dès la fabrication. Les pièces vanilla à **5 emplacements** commencent avec **2 ouverts** ; celles à **3 emplacements** commencent avec **1 ouvert**. Les pièces générées pour les races HAR commencent avec **2 ouverts**. Les autres s'ouvrent avec des ressources. La qualité de fabrication influence les propriétés de la pièce et la qualité des emplacements. Certains emplacements peuvent recevoir une rareté et un bonus de performance. La probabilité, sa diminution après chaque attribution et les raretés sont réglables.

Le **NiXe Energy use** total commence à zéro et augmente avec les implants et modules installés. L'**Energy core** apporte de la capacité **NiXe Energy max** ; les modules Battery peuvent l'augmenter davantage et ne consomment pas eux-mêmes d'énergie. Une consommation supérieure à la capacité augmente la dépense de Nichrome. Le module Global Efficiency se place uniquement sur le core et réduit la consommation des implants. Le réglage *Replace vanilla bionics* est désactivé par défaut.

## Modules et améliorations Mk

Les modules couvrent le travail, le combat, la santé, la capacité énergétique et le Nichrome. Leurs effets sont attachés à des pièces BioniXe compatibles, puis évoluent avec leur niveau **Mk**. La plupart atteignent Mk.5 ; les plafonds propres à chaque module sont visibles dans les options, notamment Battery Mk.10 et Performance Mk.4 par défaut. Les niveaux supérieurs demandent progressivement de l'acier, du plasteel, des composants avancés et des pièces de module archotech.

Les options permettent, pour chaque module, de modifier les statistiques par Mk, la consommation d'énergie, le Mk maximal, les pièces compatibles, l'activation et la règle **unique par BioniXe**. Cette dernière interdit deux exemplaires du même module dans une seule pièce, tout en permettant un exemplaire dans plusieurs pièces. Si la pénalité des doublons est active, des modules identiques dans une même pièce coûtent davantage d'énergie ; sa valeur se règle dans l'onglet Général.

Les **modules personnalisés** se créent depuis l'onglet Modules. On choisit leur nom, leurs statistiques parmi les StatDefs disponibles, leurs valeurs, leur énergie, leur Mk maximal et les pièces compatibles. Ce sont de véritables objets fabricables ; les emplacements personnalisés inutilisés peuvent être désactivés ou supprimés dans les options.

## Nichrome

Le **Nichrome compacté** apparaît en filons de 10 à 20 blocs, avec une commonality de **0,5** en surface et de **2** en profondeur ; chaque bloc donne **40 Nichrome brut**. Le brut peut être raffiné en **Nichrome pur**. La BioniXe workbench fabrique aussi, par lots de **5**, des capsules coupées, normales et pures. Le brut et le pur peuvent également être consommés.

Le besoin Nichrome a une capacité de **100** par défaut. Sa dépense de base est de **2 par jour et par BioniXe** installé, plus **1 par jour et par module**. Il ne se remplit pas naturellement : le colon consomme les produits autorisés jusqu'à la cible de réserve réglée sur sa barre. Le joueur peut autoriser ou interdire chaque produit ; le Nichrome brut et le Nichrome pur sont désactivés par défaut pour l'approvisionnement automatique. Un ordre peut consommer plusieurs capsules, jusqu'à 10. Quand plusieurs produits sont pris, **le dernier effet temporaire remplace les précédents** ; leurs apports de Nichrome restent acquis.

| Produit | Nichrome restauré | Effet temporaire de 1 jour |
| --- | ---: | --- |
| Nichrome brut | 100 | Seuil bas +20 points, seuil haut −20 points, risque de Nichrome Psycho +20 points |
| Capsule coupée | 10 | Seuil bas +10 points, seuil haut −10 points |
| Capsule normale | 10 | Aucun |
| Capsule pure | 10 | Performance des BioniXe et de leurs modules +10 % |
| Nichrome pur | 50 | Aucun |

Les seuils sont réglables : **30 %** pour la zone basse et **70 %** pour la zone haute par défaut. À zéro Nichrome, la performance des BioniXe et de leurs modules est réduite de **80 %** ; dans la zone basse, de **40 %** ; dans la zone haute, elle augmente de **20 %** et expose à **Nichrome Psycho**. Une crise accélère la consommation à au moins 200 Nichrome par jour et augmente progressivement la performance. Elle se termine quand la réserve atteint zéro ou à la durée limite configurée ; selon les options, une explosion peut blesser les proches et faire tomber les BioniXe et le core du colon, les modules restant dans leurs pièces. Si le système Nichrome est désactivé, sa barre disparaît et ses modificateurs de performance ne s'appliquent pas.

## Compatibilité et réglages

**Humanoid Alien Races (HAR)** est une intégration facultative. Le mod recherche les bioniques destinés aux nouveaux sites d'installation des races et crée les pièces BioniXe adaptées. Avec **Unified version**, activée par défaut, des sites d'installation portant le même nom sont regroupés en une pièce utilisable sur les races concernées. Les bioniques installés uniquement sur des parties vanilla sont ignorés. Le changement de ce mode demande un redémarrage du jeu, car les définitions sont créées au chargement. L'onglet **Extensions** montre les mods détectés. **Bionic Icons** fournit des icônes lorsque présent ; **Nice Bill Tab** est pris en compte par l'interface.

Une prochaine mise à jour est prévue pour Combat Extended.

Les options sont réparties entre **Général**, **BioniXe**, **Modules**, **Nichrome** et **Extensions**. On y règle notamment les emplacements, les bonus, les modules personnalisés, la consommation, les seuils et la crise. Le bouton rouge de désinstallation prépare une copie de sauvegarde débarrassée des éléments BioniXe ; conservez aussi la sauvegarde originale.

