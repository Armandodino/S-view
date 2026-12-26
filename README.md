# S-view

S-view est une application Windows qui réunit la supervision des serveurs Linux, la disponibilité des sites web, la gestion des fichiers cloud et le suivi des abonnements. Elle signale les incidents et les retours à la normale, quel que soit l’hébergeur. Le S de S-view signifie « serveurs ».

Conçu et développé par **Armando ANZAN**.

![Accueil de S-view, thème clair](docs/apercu.png)

*Captures avec des données fictives. Le registre est vide au premier démarrage.*

## Installation

Téléchargez **S-view-Setup-x64.exe** dans les [versions de S-view](https://github.com/Armandodino/S-view/releases/latest). Quittez S-view depuis son icône près de l’horloge, lancez le programme puis ouvrez S-view depuis le menu Démarrer. Windows 10 ou 11 x64 et .NET Framework 4.8 sont nécessaires. L’installation s’effectue pour votre compte Windows.

Si vous utilisez la version 0.1, installez la version actuelle par-dessus. Depuis 0.2.0, utilisez **Mises à jour → Vérifier → Installer**. Aucune désinstallation préalable n’est nécessaire. Le registre reste dans `%LOCALAPPDATA%\S-view\Registre\registre.json`. Pour conserver une copie, utilisez **Exporter**.

## Commencer en trois étapes

1. Dans **Abonnements**, cliquez sur **Ajouter** et choisissez Serveur, Domaine, Sauvegarde ou Autre service.
2. Nommez le service. Précisez le fournisseur et l’échéance du contrat. Si vous ne la connaissez pas encore, laissez la case de date décochée.
3. Enregistrez. Les échéances proches apparaissent en haut du tableau. Un clic sur une ligne rouvre la fiche. **F1** ouvre l’aide complète.

## Les pages

| Page | Utilisation |
| --- | --- |
| Accueil | État général, points à traiter et ressources du premier serveur. |
| Serveurs | Courbes, disques, programmes les plus actifs, services en échec et fichiers contrôlés. |
| Terminal | Sessions SSH et PowerShell dans des onglets. |
| Cloud | Parcourir, envoyer, télécharger, créer un dossier, renommer, supprimer, créer un lien public. |
| Sites | État, temps de réponse, certificat et courbe de disponibilité. |
| Abonnements | Échéances, import et export du registre, rappels pour l’agenda. |
| Paramètres | Compte LWS, clouds, serveurs, thème et contrôles automatiques. |

![Page Serveurs, thème sombre](docs/supervision.png)

## Connecter un service

| Service | À fournir | Remarques |
| --- | --- | --- |
| Serveur Linux | Adresse, utilisateur et port SSH | Les mesures utilisent OpenSSH, une clé déjà chargée et une empreinte déjà vérifiée. Un compte sans droits suffit. |
| Terminal | Compte et clé facultatifs dans la fiche | La session a tous les droits du compte choisi. |
| Nextcloud | Adresse du site, identifiant et mot de passe d’application | S-view trouve l’adresse WebDAV. |
| LWS | Numéro client et clé API depuis une adresse IP autorisée | Relu toutes les 6 heures. |
| Site | Adresse https:// | Vérifié toutes les 5 minutes, sans identifiant. |

Le débit réseau additionne les interfaces hors boucle locale, il est indicatif. Une suppression dans Nextcloud passe par sa corbeille si elle est active.

## Nouvelles versions

S-view vérifie par défaut les versions stables de [Armandodino/S-view](https://github.com/Armandodino/S-view) à l’ouverture, puis toutes les 30 minutes. Une notification Windows et un bouton vert en haut de S-view signalent une version prête. Un clic sur l’un ou l’autre suffit : S-view se ferme, s’installe et se rouvre. 

La croix masque S-view près de l’horloge Windows. Les contrôles et notifications activés dans Paramètres continuent pendant la session, ordinateur éveillé et connecté. Double-cliquez sur l’icône ou relancez le raccourci pour revenir. Si un mot de passe est configuré, la fenêtre se verrouille quand vous la masquez. Pour arrêter la surveillance, faites un clic droit sur l’icône puis choisissez « Quitter S-view ». Après installation, S-view démarre en arrière-plan à l’ouverture de votre session Windows. Les contrôles SSH et web activés fonctionnent même si l’interface est verrouillée. Le déverrouillage reste nécessaire pour les accès chiffrés, notamment LWS et le cloud. Pour désactiver le lancement automatique, désactivez S-view dans les applications de démarrage de Windows. La version portable ne crée aucun raccourci de démarrage.

 Pour installer sans intervention lors des prochaines publications, ouvrez **Mises à jour**, cliquez sur **Vérifier**, contrôlez le nom du dépôt puis cochez **Installer en quittant S-view**. La case est disponible une fois le dépôt identifié. Dans ce cas, S-view ne se rouvre pas tout seul.

L’accès aux publications est anonyme. Si le dépôt est privé ou si aucune version n’a été publiée, le tableau reste disponible. Le logiciel ne demande aucun jeton GitHub. L’installateur ne possède pas de signature Authenticode. Consultez [les garanties et limites](SECURITY.md).

## Développement

L’application distribuée est écrite en **C# Windows Forms** pour .NET Framework 4.8. Le dossier [prototype-tauri](prototype-tauri/) conserve la première version Rust et son interface web. Le programme Windows et les mises à jour sont construits à partir des sources C# de la racine.

Sur Windows x64, installez Inno Setup 6 avec la traduction française puis exécutez ces commandes PowerShell à la racine.

```powershell
.\Compiler.ps1
.\Verifier-Installation.ps1
```

Le premier script compile, teste et crée `native\S-view-Setup-x64.exe`. Le second installe les fichiers dans un dossier temporaire isolé et compare les empreintes. Les tests utilisent des données fictives et ne contactent aucun service.

| Fichier | Rôle |
| --- | --- |
| SView.cs, ScaledForm.cs | Fiches, registre, thèmes et mise à l’échelle |
| MainWindow.cs, Pages.cs, Controls.cs, Lock.cs, Pdf.cs, Cloud.cs, Settings.cs, Dashboard.cs | Fenêtre, pages et courbes |
| Terminal.cs, Vt.cs, Pty.cs | Terminal : affichage, séquences et console Windows |
| Network.cs, Ssh.cs, Linux.txt | LWS, WebDAV, sites et relevé Linux |
| Vault.cs, Updates.cs | Coffre de Windows et mises à jour |
| OfflineTests.cs, WindowTest.cs, UpdateTests.cs | Tests |

[Guide complet](Demarrage.txt) · [Préparer GitHub et publier](docs/PUBLICATION.md) · [Notes de version](CHANGELOG.md) · [Sécurité](SECURITY.md)
