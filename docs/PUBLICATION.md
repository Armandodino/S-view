# Publication de S-view

Dépôt cible proposé pour le compte Armandodino — [Armandodino/S-view](https://github.com/Armandodino/S-view). Cette adresse est aussi celle utilisée dans le client. Le dépôt doit exister avant le premier envoi.

## Présentation du dépôt

**Nom** — S-view

**Description** — S-view pour Windows suit les échéances des abonnements LWS, affiche les indicateurs des serveurs Linux par SSH et permet de consulter les sauvegardes Nextcloud. Interface en français, registre local et mises à jour via GitHub Releases.

**Thèmes** — `windows` `winforms` `csharp` `dotnet-framework` `ssh` `nextcloud` `webdav` `lws` `server-monitoring` `subscriptions` `backup-monitoring` `github-actions`

**Site** — [Versions de S-view](https://github.com/Armandodino/S-view/releases)

La description et les thèmes peuvent être saisis dans la section « About » du dépôt. Après connexion de GitHub CLI au compte propriétaire, `.\Decrire-Depot.ps1` applique ces données sans modifier la visibilité du dépôt.

## Premier envoi

1. Décidez de la visibilité avant de créer le dépôt. Ce client lit les publications sans authentification. Un dépôt privé conserve le code privé, mais l’installation automatique depuis ce dépôt est alors indisponible. N’ouvrez jamais les données de votre registre au public.
2. Avec le compte Armandodino sur GitHub, créez un dépôt vide nommé S-view. Si un dépôt existe déjà à cette adresse, vérifiez son contenu et son propriétaire avant tout envoi. N’écrasez pas un historique existant.
3. Utilisez une connexion GitHub autorisée pour ce dépôt. La session du site web, Git local et la connexion à l’assistant sont indépendants. Ne collez aucun jeton dans le projet ou dans une conversation.
4. Dans le dossier du projet local, contrôlez la branche **main**, le contenu du commit et la destination avec les commandes suivantes.

```powershell
git status
git ls-files
git remote -v
```

Si vous partez du ZIP, décompressez-le dans un nouveau dossier. Il ne contient pas l’historique Git. Dans la racine extraite, créez le dépôt avant les vérifications précédentes.

```powershell
git init -b main
git add .
git diff --cached --stat
git commit -m "S-view 0.2.0 pour Windows"
git remote add origin https://github.com/Armandodino/S-view.git
git tag v0.2.0
```

Après vérification et accord de publication, envoyez la branche, puis la balise. L’envoi de la balise lance la création d’une version stable.

```powershell
git push -u origin main
git push origin v0.2.0
```

## Que fait GitHub Actions ?

- Une proposition de modification ou un envoi sur main déclenche la compilation, les tests hors ligne et l’essai du programme d’installation dans un dossier isolé.
- Une balise de forme **vX.Y.Z** relance ces contrôles. Le numéro doit correspondre au binaire. Les notes françaises doivent exister dans `docs/versions/X.Y.Z.md`.
- Seul le travail de publication reçoit le droit d’écrire des versions dans le dépôt Armandodino/S-view. Il utilise le jeton temporaire fourni par GitHub Actions.
- La publication commence par un brouillon contenant **S-view-Setup-x64.exe**, **S-view-Windows-Sources.zip** et **SHA256SUMS.txt**. La comparaison avec l’empreinte renvoyée par GitHub précède la publication.
- Vérifiez le résultat sous **Actions**, puis **Releases**. En cas d’échec du contrôle après envoi, examinez le brouillon et les journaux avant de relancer. Ne remplacez pas un fichier déjà distribué sous le même numéro.

## Versions suivantes

Créez les notes de la prochaine version, par exemple `docs/versions/0.2.1.md`. Mettez à jour le journal des modifications. Depuis le projet, exécutez les commandes suivantes en adaptant le numéro.

```powershell
.\Preparer-Version.ps1 -Version 0.2.1
.\Compiler.ps1
.\Verifier-Installation.ps1
git diff
git add -u
git add docs/versions/0.2.1.md
git diff --cached --stat
git commit -m "Préparer S-view 0.2.1"
git tag v0.2.1
git push origin main
git push origin v0.2.1
```

Les postes équipés de S-view 0.2.0 ou ultérieur détectent une version stable de numéro supérieur. Si une installation automatique a été autorisée, la mise à niveau intervient après fermeture de la fenêtre. Dans le cas contraire, le bouton **Installer** apparaît dès que le téléchargement est vérifié.

## Vérification sur un poste pilote

Sur une machine de test, installez la version précédente, saisissez une fiche fictive et publiez une version plus récente. Dans **Mises à jour**, lancez **Vérifier**, confirmez la source et activez l’installation à la fermeture. Quittez S-view, attendez la fin de l’installation, rouvrez-le, puis contrôlez le numéro et la présence de la fiche. Réalisez cet essai avant de généraliser la diffusion.
