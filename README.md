# S-view

**Suivre ses abonnements, ses serveurs et ses sauvegardes depuis Windows.** Le S de S-view signifie « serveurs ».

S-view rassemble dans une même fenêtre les échéances de tous vos fournisseurs, les mesures de vos serveurs Linux et vos sauvegardes WebDAV. Le tableau fonctionne hors connexion. La consultation des services distants est facultative.

![Tableau de S-view avec trois fiches fictives](docs/apercu.png)

*Capture de l’application avec les données fictives des tests. Le registre est vide au premier démarrage.*

## Installation

Téléchargez **S-view-Setup-x64.exe** dans les [versions de S-view](https://github.com/Armandodino/S-view/releases/latest). Fermez S-view, lancez le programme puis ouvrez S-view depuis le menu Démarrer. Windows 10 ou 11 x64 et .NET Framework 4.8 sont nécessaires. L’installation s’effectue pour votre compte Windows.

Si vous utilisez la version 0.1, installez la version actuelle par-dessus. Depuis 0.2.0, utilisez **Mises à jour → Vérifier → Installer**. Aucune désinstallation préalable n’est nécessaire. Le registre reste dans `%LOCALAPPDATA%\S-view\Registre\registre.json`. Pour conserver une copie, utilisez **Exporter**.

## Commencer en trois étapes

1. Cliquez sur **Ajouter** et choisissez Serveur, Domaine, Sauvegarde ou Autre service.
2. Nommez le service. Précisez le fournisseur et l’échéance du contrat. Si vous ne la connaissez pas encore, laissez la case de date décochée.
3. Enregistrez. Les échéances proches apparaissent en haut du tableau. Un clic sur une ligne rouvre la fiche. **F1** ouvre l’aide complète.

## À quoi sert chaque commande ?

| Commande | Utilisation |
| --- | --- |
| Ajouter | Enregistrer le service, son offre, la date et le mode de renouvellement. Les champs SSH restent facultatifs. |
| Importer | Ajouter les fiches d’un registre JSON S-view. Les doublons de même nom et de même type sont ignorés. |
| Exporter | Créer une copie du registre complet, même si la liste est filtrée. Ce fichier peut contenir des noms d’utilisateurs et des adresses SSH. |
| Rechercher | Filtrer par nom, fournisseur, offre ou adresse de serveur. |
| Tous les services | Sélectionner un type de contrat, les échéances sous 30 jours, les dates dépassées ou les fiches sans date. |
| Exporter les rappels | Produire un calendrier ICS à importer dans votre agenda, avec alarmes à J−30, J−7 et J−1. |
| Paramètres | Connecter le compte LWS, les clouds et les serveurs, tester les accès et régler les contrôles automatiques. |
| Ouvrir | Dans la colonne Site, ouvrir le site de la fiche dans le navigateur. |
| Serveurs SSH | Vérifier un serveur Linux, tous les serveurs renseignés ou activer un relevé toutes les minutes. |
| Fichiers cloud | Parcourir les dossiers d’un Nextcloud ou d’un service WebDAV et consulter les noms, volumes, dates de modification et quotas disponibles. |
| Aide | Lire le guide intégré, y compris hors connexion. Survolez aussi les champs pour afficher une explication. |
| Mises à jour | Vérifier la version installée, chercher une publication et choisir si elle doit être installée à la fermeture. |

## Supervision visuelle

![Vue en direct avec données de démonstration](docs/supervision.png)

*Exemple de test avec deux fichiers attendus, dont un fichier vide.*

Dans **Serveurs SSH**, sélectionnez un serveur Linux et ouvrez **Vue en direct**. Les graphiques affichent jusqu’à 90 mesures pendant la session. La vue calcule le débit moyen entre deux relevés espacés de dix secondes. Le premier point utilise une seconde de mesure. Le trafic de toutes les interfaces hors boucle locale est additionné, y compris les interfaces virtuelles. Les valeurs sont indicatives et peuvent compter un même flux plusieurs fois. Les interruptions de collecte laissent un vide dans les courbes.

Un avertissement apparaît dès 90 % d’utilisation CPU, RAM ou disque racine, en cas d’erreur ou de perte réseau observée, ou quand un fichier attendu pose problème. Cliquez sur **Choisir les fichiers** pour renseigner jusqu’à 16 chemins absolus, un par ligne. Les contrôles vérifient le type, les droits de lecture et la taille non nulle. Les chemins sont inclus dans le registre et les exports. Aucun contenu de fichier ou de paquet réseau n’est collecté.

## Comment lire les données ?

**Expiration** est la date d’échéance du contrat. **Délai** donne le nombre de jours restants. Une date passée reste visible jusqu’à sa correction. **Renouvellement** indique le choix enregistré localement. Le modifier ne déclenche aucun paiement. **État** indique si le site répond et si son certificat reste valable au moins 14 jours. Pour un serveur, il affiche le dernier relevé SSH. Le détail indique la mémoire, le disque racine, la charge sur une minute et le temps de fonctionnement.

L’API LWS consultée donne les échéances des hébergements associés à des domaines. Si le nom de domaine a son propre contrat, vérifiez sa date dans LWS Panel. Les échéances VPS et Nextcloud sont saisies manuellement. La présence d’un fichier dans Nextcloud ne confirme pas qu’il est restaurable.

| Accès | Informations à fournir dans S-view uniquement | Fréquence dans l’application ouverte |
| --- | --- | --- |
| LWS | Numéro client sans le préfixe LWS-, clé API de production et adresse IP autorisée | À la connexion puis toutes les 6 h |
| SSH | Hôte, utilisateur, port et client OpenSSH Windows configuré avec une clé et une empreinte d’hôte déjà vérifiée | Sur demande ou toutes les 60 s après activation |
| Nextcloud | Adresse habituelle du site, identifiant et mot de passe d’application dédié | À l’ouverture du dossier, sur demande et toutes les 5 min |

## Nouvelles versions

S-view vérifie par défaut les versions stables de [Armandodino/S-view](https://github.com/Armandodino/S-view) à l’ouverture, puis toutes les 30 minutes. Une notification Windows et un bouton dans S-view signalent une version prête. L’application doit rester ouverte, éventuellement réduite. Pour installer sans intervention lors des prochaines publications, ouvrez **Mises à jour**, cliquez sur **Vérifier**, contrôlez le nom du dépôt puis cochez **Installer à la fermeture de S-view**. La case est disponible une fois le dépôt identifié. Après l’installation, rouvrez S-view.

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
| SView.cs | Validation des fiches, registre local et contrôles visuels partagés |
| MainWindow.cs, ScaledForm.cs, Dashboard.cs | Tableau, formulaires, mise à l’échelle et aide intégrée |
| Settings.cs, Vault.cs | Paramètres, connexions et coffre de Windows |
| Network.cs | Lecture des API LWS et WebDAV, état des sites |
| Ssh.cs, Linux.txt | Validation de la cible et relevé Linux en lecture seule |
| Updates.cs | Recherche de versions, téléchargement, vérification et installation |
| OfflineTests.cs, WindowTest.cs, UpdateTests.cs | Tests des connecteurs, de l’affichage et des mises à jour |
| Windows.iss, app.manifest | Installation par utilisateur et prise en charge des écrans Windows |
| .github/workflows/windows.yml | Contrôles des contributions et publication des versions stables |

[Guide complet](Demarrage.txt) · [Préparer GitHub et publier](docs/PUBLICATION.md) · [Notes de version](CHANGELOG.md) · [Sécurité](SECURITY.md)
