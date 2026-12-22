# Installateur TeinteLab

Installateur **Inno Setup 6**, par utilisateur (aucun droit admin requis),
en français et en anglais.

## Construire

Depuis un checkout local (pas le partage NAS : `mt.exe` échoue sur les
chemins UNC) :

```powershell
.\installer\build-installer.ps1
```

Le script publie en Release, lit la version dans
`src/TeinteLab.App/TeinteLab.App.csproj` et produit
`dist/TeinteLab-Setup-<version>.exe`.

## Mise à jour

L'**AppId stable** dans `TeinteLab.iss` fait reconnaître une installation
précédente : le nouveau setup remplace `TeinteLab.exe` en place (même
dossier, même groupe de démarrage) et ferme/relance l'app si besoin.

Aucune donnée utilisateur n'est touchée, car tout vit **hors** du dossier
d'installation :

| Données | Emplacement |
|---|---|
| Profils (JSON + ICC TeinteLab) | `%APPDATA%\TeinteLab\profiles` |
| Préférences (langue) | `%LocalAppData%\TeinteLab\preferences.json` |
| Journal de sécurité | `%LocalAppData%\TeinteLab\journal` |

La désinstallation ne supprime que le dossier d'installation : profils,
préférences et associations ICC Windows restent intacts (suppression d'un
profil = panneau Options de l'app).

## Limites actuelles

- **Non signé** : Windows SmartScreen affichera un avertissement la
  première fois. Il faudra un certificat de signature de code (OV/EV) pour
  le supprimer durablement.
- `WindowsPackageType=None` : l'app reste unpackagée (single-file,
  self-contained). MSIX a été écarté : conteneurisation des données et
  gestion des profils ICC en scope système compliqueraient le modèle actuel.
