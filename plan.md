# plan.md : TeinteLab, éditeur de couleurs par écran pour Windows 11

*Nom de travail. Version 2, mise à jour le 27 novembre 2026 avec les décisions de la section 16.*

## 1. Vision
Choisir un écran, l'ajuster en temps réel et appliquer le résultat **à tout Windows sur cet écran seulement**. Les réglages compatibles sont enregistrés dans un profil ICC nommé ; les autres sont appliqués par un filtre actif.

**Usage :** personnel ou libre, publié sur GitHub par le propriétaire du projet.
**Limite :** sans sonde de mesure, il s'agit d'un ajustement visuel et non d'une calibration certifiée.

## 2. Architecture à deux couches

| Couche | Rôle | Active si l'application est fermée |
|---|---|---|
| **1. Profil Windows** (ICC avec tag MHC2) | Matrice et courbes, appliquées par le GPU | Oui |
| **2. Filtre actif** (capture, shader, superposition) | Netteté, vibrance, couleurs ciblées | Non : TeinteLab doit rester en arrière-plan |

| Réglage | Couche | Export .cube |
|---|---|---|
| Luminosité, contraste, ombres, hautes lumières | Profil | Oui |
| Niveaux de noir et de blanc, gamma | Profil | Oui |
| Température, teinte, gains RVB | Profil | Oui |
| Saturation globale, rotation de teinte globale | Profil (approximation matricielle) | Oui |
| Vibrance | Filtre | Oui |
| Teinte, saturation, luminance par couleur | Filtre | Oui |
| Netteté | Filtre | Non |

Pourquoi deux couches :
- Windows n'expose son pipeline couleur matériel qu'au moyen d'un profil ICC contenant le tag privé **MHC2** : une matrice et des LUT 1D.
- Une matrice ne peut pas isoler une plage de teintes.
- La netteté dépend des pixels voisins, alors qu'un profil transforme chaque couleur isolément.

**Règle :** chaque réglage est appliqué par une seule couche à la fois, pour éviter la double correction.

### Couverture attendue de « tout Windows »
À confirmer en phase 0.

| Contenu sur l'écran choisi | Profil | Filtre |
|---|---|---|
| Bureau et fenêtres courantes | Oui | Oui |
| Jeux fenêtrés ou sans bordure | Oui | Oui, avec latence ajoutée |
| Plein écran exclusif | À vérifier | Non prévu |
| Contenu protégé (DRM) | À vérifier | Non : risque de zone noire, suspendre le filtre |
| Menu Démarrer, notifications | À vérifier | Peuvent passer au-dessus du filtre |
| Écran de verrouillage, demandes UAC | À vérifier | Non |

Avec les API officielles, le filtre ne garantit donc **pas une couverture à 100 %**.

### Méthodes écartées
- **Injection dans DWM** (famille dwm_lut) : méthode non officielle, sensible aux mises à jour de Windows. Escape from Tarkov a bloqué dwm_lut en 2023. Le projet d'origine est sous GPL-3.0 et désactive DirectFlip et MPO sur l'écran filtré. Une LUT 3D seule ne fournit pas la netteté.
- **uiAccess** pour passer au-dessus de l'interface système : exige une signature et une installation protégée, et Microsoft le réserve aux technologies d'assistance.
- **`SetDeviceGammaRamp`** : déconseillé par Microsoft, peut être ignoré sans erreur.

## 3. Portée

### Version 1
- Windows 11, **SDR seulement**, multi-écran.
- Réglages de base et avancés, aperçu en temps réel.
- Profil nommé, installé, associé à l'écran et restaurable.
- Filtre actif sur l'écran choisi, icône de zone de notification, démarrage avec la session (au choix).
- Projets .json, préréglages, export .cube.
- Publication libre sur GitHub.

### Hors portée
- **HDR : aucun support.** Si HDR est actif sur l'écran, l'édition et le filtre sont désactivés avec une explication.
- **Sonde colorimétrique : pas pour le moment.**

### Idées pour plus tard
Profils par application ou par jeu, réglages matériels du moniteur (DDC/CI), sonde colorimétrique.

## 4. Parcours utilisateur
1. Choisir un écran (carte des écrans, bouton « Identifier »).
2. L'application lit et sauvegarde le profil actif.
3. Ajuster ; le rendu change en direct sur cet écran.
4. Comparer avant/après.
5. Nommer et enregistrer : le profil est installé, le projet .json conserve tous les réglages.
6. Confirmer dans les 15 secondes, sinon retour automatique.
7. Fermer la fenêtre : l'application reste dans la zone de notification tant que le filtre est utile. La quitter retire le filtre et conserve le profil.

## 5. Interface

```
┌──────────────────────────────────────────────────────────────────┐
│ TeinteLab     [Écran 1 ▾] [Identifier]        SDR · MHC2 pris en charge │
├────────────────────────────────────┬─────────────────────────────┤
│                                    │ [De base] [Avancé]          │
│   Aperçu : mire ou image           │  Lumière     ──●──   0   (P)│
│   Avant │ Après                    │  Couleur     ──●──   6500 K (P)│
│                                    │  Netteté     ●────   0   (F)│
│   Courbes R V B                    │  Par couleur ● ● ● ● ● ● ● ● (F)│
├────────────────────────────────────┴─────────────────────────────┤
│ [Réinitialiser] [Annuler]  Filtre actif ⏻   [Enregistrer…]       │
└──────────────────────────────────────────────────────────────────┘
(P) = profil Windows   (F) = filtre actif
```

La fenêtre d'enregistrement énumère les réglages qui exigent le filtre actif.
Un indicateur montre en tout temps si le filtre est actif, suspendu ou arrêté.

## 6. Réglages (plages initiales, à valider à l'écran)

| Réglage | Plage | Neutre |
|---|---|---|
| Luminosité (tons moyens) | -0,5 à +0,5 | 0 |
| Contraste | -0,5 à +0,5 | 0 |
| Ombres | -0,5 à +0,5 | 0 |
| Hautes lumières | -0,5 à +0,5 | 0 |
| Niveau de noir | 0 à 0,10 | 0 |
| Niveau de blanc | 0,90 à 1 | 1 |
| Gamma (référence 2,2) | 1,8 à 2,6 | 2,2 |
| Température | 4000 à 9300 K | 6500 K (D65) |
| Teinte vert-magenta | -100 à +100 | 0 |
| Gains R, V, B | 0,80 à 1 | 1 |
| Saturation | 0 à 150 % | 100 % |
| Vibrance | -100 à +100 | 0 |
| Netteté | 0 à 100 | 0 |
| Par couleur : teinte | -30° à +30° | 0 |
| Par couleur : saturation | -100 à +100 | 0 |
| Par couleur : luminance | -50 à +50 | 0 |

Huit plages de couleur : rouge, orange, jaune, vert, cyan, bleu, violet, magenta. Pipette avec largeur et adoucissement réglables.

## 7. Architecture logicielle

```
UI (WinUI 3, MVVM) + icône de notification
        │  AdjustmentState (source unique de vérité)
        ▼
ColorEngine (C# pur, testable)
   ├── MatrixBuilder ─┬─► ProfileWriter (ICC + MHC2) ─► WindowsColorService
   ├── CurveBuilder  ─┘
   └── Lut3DBuilder  ───► LiveFilter (capture, D3D11/HLSL, superposition) + export .cube
DisplayService (détection)   SafetyService (journal, restauration)   Watchdog
```

### Technologies
| Besoin | Choix |
|---|---|
| Langage et runtime | C#, .NET 10 LTS |
| Interface | WinUI 3, Windows App SDK stable (2.7.0 au 17 nov. 2026) |
| GPU | Direct3D 11, HLSL, Vortice.Windows |
| Capture | Windows.Graphics.Capture ; Desktop Duplication à évaluer en solution de rechange |
| Interop Win32 | CsWin32 |
| Couleur et validation | Little CMS 2.19.1 ou plus récent |
| Tests | xUnit |
| Distribution | GitHub Releases ; MSIX ou non empaqueté, à trancher en phase 0 |

### Structure du dépôt
```
TeinteLab/
├── .github/workflows/build.yml
├── src/
│   ├── TeinteLab.App/          # vues, vues-modèles
│   ├── TeinteLab.Color/        # mathématiques couleur, sans dépendance Windows
│   ├── TeinteLab.Icc/          # lecture et écriture ICC / MHC2
│   ├── TeinteLab.Windows/      # écrans, profils, sécurité
│   ├── TeinteLab.Filter/       # capture, shaders, superposition
│   └── TeinteLab.Watchdog/     # surveillance du filtre
├── tests/
├── prototypes/                 # phase 0
├── docs/
├── .gitignore
├── LICENSE
├── README.md
├── THIRD-PARTY-NOTICES.md
├── prompt.md
└── plan.md
```

## 8. Moteur couleur

### 8.1 Matrice (lumière linéaire), couche profil
1. Température et teinte : adaptation chromatique de Bradford depuis D65.
2. Gains RVB, puis rotation de teinte globale.
3. Saturation : `S = s·I + (1-s)·[1 1 1]ᵀ·[0,2126 0,7152 0,0722]` (le blanc est préservé).
4. Mise à l'échelle pour que le blanc ne dépasse 1 sur aucun canal.
5. Conversion pour MHC2 : `A = RGB→XYZ · M · XYZ→RGB` (vecteurs colonnes, BT.709). Les 12 valeurs sont écrites en 3×4 ; Windows ignore la 4e colonne.

La saturation au-dessus de 100 % écrête les couleurs hors gamut : afficher un avertissement.

### 8.2 Courbes 1D (valeurs encodées, x entre 0 et 1), couche profil
Dans cet ordre :
1. Gamma : `x = x^(γ_canal / 2,2)`
2. Contraste : `x = x + c·x(1-x)(2x-1)`
3. Ombres : `x = x + d·x(1-x)²`
4. Hautes lumières : `x = x + h·x²(1-x)`
5. Luminosité : `x = x + b·x(1-x)`
6. Niveaux : `y = noir + x·(blanc - noir)`

Avec les plages de la section 6, chaque courbe reste croissante. Sortie : 4096 entrées par canal.

### 8.3 Réglages par couleur et vibrance, couche filtre
- Espace Oklch.
- Poids par teinte à transition douce (fenêtre en cosinus) ; chevauchements normalisés.
- Protection des gris : poids nul quand le chroma est très faible, transition progressive.
- LUT 3D de 33³ (direct) ou 65³ (export), interpolation tétraédrique.

### 8.4 Netteté, couche filtre
Masque flou en shader appliqué à la luminance, avec limite des halos, à la résolution native.

### 8.5 Ordre de traitement
Netteté → LUT 3D → linéarisation → matrice → encodage → courbes 1D.
Les deux premières étapes sont dans le filtre ; les suivantes sont dans le profil.

## 9. Temps réel et filtre actif

### Pendant l'édition
- Le profil de départ de l'écran reste appliqué par le matériel.
- Le filtre applique **tous** les ajustements en direct par-dessus.

### Après l'enregistrement
- Le profil reçoit la matrice et les courbes, composées avec la calibration de départ : `matrice = M0·M_ajust`, `LUT = L0 ∘ C_ajust`.
- La parité avec l'aperçu est attendue quand la matrice de départ M0 est neutre ; sinon, mesurer l'écart.
- Le filtre ne garde que la netteté et la LUT 3D. S'il n'y en a pas, il s'arrête : aucun coût en continu.
- La transition doit se faire sans double correction visible.

### Fonctionnement du filtre
- Capture de l'écran choisi seulement, shader, fenêtre superposée sur ce même écran.
- Fenêtre transparente aux clics, exclue de la capture avec `WDA_EXCLUDEFROMCAPTURE` pour éviter la boucle visuelle.
- Curseur non capturé, pour éviter un curseur en double (il reste non filtré).
- Suspension par raccourci, et option de suspension automatique devant une application en plein écran.
- Cible : moins de 16 ms ajoutées à 60 Hz ; mesure affichée en mode diagnostic.

### Contraintes connues
- La bordure jaune de capture peut être retirée seulement avec la capacité `graphicsCaptureWithoutBorder` et l'accord de l'utilisateur. La documentation la rattache au manifeste du paquet : tester le mode non empaqueté.
- Les captures d'écran et les diffusions ne montrent pas le filtre.
- La superposition peut ajouter de la latence et nuire à la fréquence variable (FreeSync) : à mesurer.
- Des anticheats peuvent réagir aux outils de superposition : suspendre le filtre dans les jeux concernés.

## 10. Intégration Windows
1. Énumérer les écrans (`QueryDisplayConfig`, `DisplayConfigGetDeviceInfo`) ; conserver LUID de l'adaptateur et ID de source.
2. `ColorProfileGetDeviceCapabilities` : vérifier la prise en charge.
3. `ColorProfileGetDisplayUserScope` puis `ColorProfileGetDisplayDefault` : sauvegarder l'état.
4. Générer le profil : ICC v2 ou v4, classe écran, primaires, point blanc, luminance, tag MHC2 avec métadonnées de luminance.
5. `InstallColorProfile`.
6. `ColorProfileAddDisplayAssociation`, avec ou sans valeur par défaut.
7. Relire l'association pour confirmer.

Matériel requis par Microsoft : WDDM 2.6+ (parfois plus récent) et GPU compatible (AMD RX 400+, NVIDIA GTX 10xx+, Intel 10e génération+ avec exceptions). La RX 9070 XT se situe dans la famille AMD visée ; à confirmer par l'API.

**Cohabitation**
- Partir du profil existant de l'écran et composer les ajustements par-dessus, sans empiler à chaque réédition (conserver le profil de départ dans le projet).
- À défaut, utiliser les données EDID.
- Tester avec la gestion automatique des couleurs activée et désactivée, l'Éclairage nocturne, le logiciel AMD et d'autres chargeurs de calibration.
- Fichiers créés avec un préfixe et un identifiant propres à l'application.

## 11. Sécurité et robustesse
- Journal écrit sur disque **avant** toute modification.
- Raccourci global d'urgence proposé : `Ctrl+Alt+Maj+R` (arrête le filtre et restaure le profil).
- Compte à rebours de 15 s après application.
- Processus de surveillance : si le rendu du filtre ne répond plus, fermer le filtre pour ne pas laisser une image figée à l'écran. Un bureau immobile ne doit pas être pris pour une panne.
- Restauration au démarrage suivant un plantage.
- Gestion du débranchement d'écran, de la veille, du changement de résolution et du passage en HDR.
- Désinstallation : retirer le démarrage automatique et offrir de restaurer le profil.
- Droits administrateur demandés seulement si une opération l'exige (à vérifier).
- Aucune donnée envoyée en ligne.

## 12. Publication sur GitHub
Le propriétaire du projet fait la publication lui-même.

- **Licence proposée : MIT.** Little CMS est sous MIT ; confirmer les licences de chaque dépendance dans `THIRD-PARTY-NOTICES.md`.
- **Ne pas copier de code GPL-3.0** (ShaderGlass, dwm_lut) dans un projet MIT. ShaderGlass peut servir de référence fonctionnelle ; réutiliser son code imposerait la GPL.
- README en français et en anglais : captures, prérequis, limites, restauration d'urgence, désinstallation.
- Compilation et tests avec GitHub Actions.
- Aucun certificat, clé ou fichier personnel dans le dépôt.
- Un binaire non signé peut déclencher un avertissement SmartScreen : le documenter. Un MSIX exige une signature.

## 13. Phases
Durées approximatives pour une personne à temps plein ; à réviser après la phase 0.

### Phase 0 : prototypes (2 à 3 semaines)
**Profil**
- [ ] Générer un profil MHC2 neutre, l'installer, l'associer, le retirer.
- [ ] Appliquer une matrice et une courbe visibles ; confirmer la convention matricielle.
- [ ] Mesurer le délai de réapplication.
- [ ] Tester avec et sans gestion automatique des couleurs.

**Filtre**
- [ ] Capture et superposition sur un écran parmi deux, sans boucle visuelle.
- [ ] Mesurer latence, charge GPU et effet sur FreeSync.
- [ ] Remplir le tableau de couverture de la section 2.
- [ ] Bordure jaune : comparer MSIX, non empaqueté et Desktop Duplication.

**Passage :** profil visible sur le bon écran seulement, restauration fiable, couverture et performance du filtre jugées acceptables par le propriétaire. Sinon, revoir la couche 2 avant de continuer.

### Phase 1 : fondations (1 semaine)
- [ ] Solution, intégration continue, journalisation, licence.
- [ ] Détection des écrans, SafetyService.

**Passage :** liste exacte des écrans ; restauration testée après arrêt forcé.

### Phase 2 : moteur et profils (2 semaines)
- [ ] Matrices, courbes, écriture ICC/MHC2, installation.

**Passage :** réglages neutres sans différence visible ; tests unitaires réussis.

### Phase 3 : filtre actif (2 à 3 semaines)
- [ ] Shaders, superposition, surveillance, suspension, avant/après.

**Passage :** cibles de performance atteintes ; arrêt propre dans tous les scénarios de panne testés.

### Phase 4 : interface et réglages de base (2 semaines)
- [ ] Curseurs en direct, annuler/rétablir, courbes, mires, netteté, enregistrement.

**Passage :** parcours complet ; profil toujours actif après redémarrage.

### Phase 5 : avancé (2 semaines)
- [ ] Huit plages, pipette, vibrance, LUT 3D, export .cube.

**Passage :** gris inchangés et aucune cassure visible dans les dégradés.

### Phase 6 : finition et publication (1 à 2 semaines)
- [ ] Projets, préréglages, accessibilité, français et anglais, démarrage automatique, README, paquet de version.

## 14. Tests

| Type | Contenu |
|---|---|
| Unitaires | Matrice neutre, blanc préservé, courbes croissantes, bornes |
| Binaire | Écriture puis relecture ICC ; ouverture par Little CMS |
| Comparaison | Images de référence CPU contre GPU |
| Visuel | Mires : paliers près du noir et du blanc, rampe de gris, dégradés, couleurs de référence, tons de peau |
| Parité | Comparaison à l'œil entre édition et profil enregistré (la capture d'écran ne voit pas le pipeline matériel) |
| Matériel | AMD d'abord ; NVIDIA et Intel selon les contributeurs ; un et plusieurs écrans |
| Système | Redémarrage, veille, débranchement, plantage, jeux, vidéo protégée |

## 15. Risques et critères d'acceptation

| Risque | Effet | Réponse |
|---|---|---|
| Filtre incomplet sur certains contenus | « Tout Windows » non atteint | Test en phase 0, indicateur d'état, documentation |
| Latence ou perte de FreeSync en jeu | Gêne | Suspension, filtre arrêté quand inutile |
| Filtre figé | Écran inutilisable | Surveillance et raccourci d'urgence |
| Anticheat | Blocage d'un jeu | Suspension et avertissement |
| Pilote ou écran non compatible | Profil sans effet | Détection et message clair |
| Écart entre édition et profil | Perte de confiance | Tests de parité |
| Mise à jour de Windows | Régression | API officielles, tests à chaque version |
| Conflit avec un autre outil couleur | Double correction | Détection et avertissement |

**Critères d'acceptation de la version 1**
- [ ] Un ajustement ne touche que l'écran choisi.
- [ ] Les curseurs agissent en temps réel sur cet écran.
- [ ] Les réglages s'appliquent aux contenus marqués couverts après la phase 0.
- [ ] Le profil porte le nom choisi, apparaît dans les paramètres couleur de Windows et reste actif après redémarrage.
- [ ] Le filtre reprend à l'ouverture de session si l'utilisateur l'a choisi.
- [ ] Le profil précédent est restaurable en un clic.
- [ ] Chaque réglage qui exige le filtre est annoncé.
- [ ] Un plantage ne laisse ni image figée ni profil temporaire après relance.
- [ ] Le dépôt compile à partir d'une copie neuve.

## 16. Décisions confirmées

| # | Question | Décision | Effet sur le plan |
|---|---|---|---|
| 1 | Portée des réglages | Tout Windows, sur l'écran choisi | Profil + filtre actif (méthode retenue dans ce plan) |
| 2 | HDR | Aucun support | SDR seulement ; désactivation si HDR actif |
| 3 | Diffusion | Personnelle ou libre, publication GitHub par le propriétaire | Licence libre, README, compilation automatisée |
| 4 | Sonde colorimétrique | Pas pour le moment | Ajustement et validation visuels |

## Références
- [Pipeline de calibration matériel et tag MHC2](https://learn.microsoft.com/en-us/windows/win32/wcs/display-calibration-mhc)
- [Profils ICC et Advanced Color](https://learn.microsoft.com/en-us/windows/win32/wcs/advanced-color-icc-profiles)
- [ColorProfileAddDisplayAssociation](https://learn.microsoft.com/en-us/windows/win32/api/icm/nf-icm-colorprofileadddisplayassociation)
- [SetWindowDisplayAffinity](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity)
- [Bordure de capture (IsBorderRequired)](https://learn.microsoft.com/en-us/uwp/api/windows.graphics.capture.graphicscapturesession.isborderrequired)
- [Exigences uiAccess](https://learn.microsoft.com/windows/win32/winauto/uiauto-securityoverview)
- [SetDeviceGammaRamp](https://learn.microsoft.com/en-us/windows/desktop/api/wingdi/nf-wingdi-setdevicegammaramp)
- [Versions du Windows App SDK](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/downloads)
- [ShaderGlass, superposition avec shaders](https://github.com/mausimus/ShaderGlass)
- [dwm_lut](https://github.com/ledoge/dwm_lut)
- [Blocage de dwm_lut par Escape from Tarkov](https://consolepcgaming.com/escape-from-tarkov-blocks-dwm_lut-to-retain-fairplay)
- [MHC2Gen, outil communautaire](https://github.com/dantmnf/MHC2)
