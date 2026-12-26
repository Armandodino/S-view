# S-view · version de travail 0.1

Application Windows en français pour surveiller les abonnements LWS, des VPS Linux accessibles en SSH et un dossier de sauvegardes Nextcloud. Dans S-view, le « S » signifie « serveurs ». L’interface s’ouvre sur un seul écran. Cliquez sur une fiche pour voir les détails.

## Essai immédiat sans installation

Ouvrez **ui/index.html** dans Microsoft Edge ou Chrome. Le fichier autonome **S-view.html** livré à part présente la même interface. Gardez toujours le même fichier au même emplacement et le même profil de navigateur pour retrouver le registre.

1. L’application ouvre votre registre local, vide au premier lancement. Choisissez **Serveur VPS**, **Nom de domaine** ou **Nextcloud**, ou importez un registre existant. Aucun exemple n’est ajouté automatiquement.
2. Le lien **Voir un exemple** présente des données fictives séparées. Il reste accessible dans les réglages quand des fiches existent. Sélectionnez **Mes données** pour quitter cet espace temporaire.
3. Indiquez le nom du service, son offre et la date de LWS Panel au format jour/mois/année ou avec le calendrier. Laissez la date vide si elle est inconnue. Utilisez **Accès SSH** uniquement si vous voulez renseigner un serveur. Pour les services suivants, choisissez **Ajouter**.
4. Cliquez sur la synthèse des échéances pour afficher les abonnements arrivant à terme sous 30 jours et les dates dépassées. Cliquez sur une ligne, puis sur **Modifier**, pour mettre à jour la date après renouvellement.
5. Utilisez **Exporter les rappels** pour obtenir un fichier iCalendar. Il contient trois alarmes par échéance datée, à J−30, J−7 et J−1. Importez-le dans votre agenda et vérifiez que celui-ci conserve les alarmes. Les dates passées, les réglages de notifications et les doublons sont gérés par votre agenda. L’export est ponctuel. Après un changement, mettez aussi votre agenda à jour.
6. Dans la roue dentée, utilisez **Exporter le registre** pour conserver une copie JSON. Le navigateur et l’application Windows ont des stockages distincts. Utilisez **Importer un registre** pour les transférer. L’import ajoute les fiches absentes et ignore les doublons de même type et de même nom. Il ne lance aucune connexion et les dates importées deviennent manuelles.

Le registre personnel utilise le stockage local du navigateur ou de la WebView. Il n’est pas chiffré par l’application. Un changement de chemin, le nettoyage des données, la navigation privée ou un changement de profil peuvent rendre le registre inaccessible. Sauvegardez-le régulièrement. Les exports contiennent des noms de services et éventuellement des adresses et utilisateurs SSH. Protégez-les et n’inscrivez aucun secret dans les libellés. Ouvrez une seule fenêtre pour modifier un registre donné.

### Retrouver un registre existant

Si vous utilisiez déjà le fichier HTML sous son ancien nom, votre navigateur peut isoler le stockage par chemin. Si le nouveau registre apparaît vide, ouvrez votre ancien fichier dans le même navigateur, puis choisissez **Réglages → Exporter le registre**. Dans S-view, sélectionnez **Ouvrir un registre** et importez le fichier JSON. Conservez votre ancienne copie jusqu’à vérification des données.

## Version Windows en Rust

Le moteur Rust utilise Tauri 2 et WebView2. Le thème utilise des gris neutres et la police Segoe UI Variable lorsqu’elle est disponible. L’effet acrylique du bureau dépend des réglages et de la version de Windows. Le fichier HTML utilise un fond gris uni avec un flou local sur les fenêtres de détail. Les fichiers de l’interface sont embarqués à la compilation. Aucun serveur HTTP local et aucune installation Node.js ne sont nécessaires pour faire fonctionner l’application.

**État de cette livraison** — Les parcours de l’interface ont été testés avec Edge et des réponses simulées. Le compilateur Rust était absent et son téléchargement inaccessible dans l’environnement de création. La compilation, les tests Rust et les connexions aux comptes réels restent à vérifier. Cette version est destinée à un premier essai. Conservez les notifications et le suivi LWS habituels.

### Construire l’application

1. Décompressez tout le dossier dans un chemin local accessible en écriture.
2. Prévoyez [Rust stable avec rustup](https://rustup.rs/), les [outils de développement C++ de Visual Studio et le SDK Windows](https://visualstudio.microsoft.com/fr/visual-cpp-build-tools/) ainsi que [WebView2](https://developer.microsoft.com/fr-fr/microsoft-edge/webview2/). Utilisez la chaîne Rust MSVC x64. La première compilation récupère des dépendances sur Internet.
3. Double-cliquez sur **Compiler-Windows.cmd**. Le script exécute les tests Rust, construit le programme puis lance **S-view.exe** en cas de succès. Les messages de compilation restent visibles si une étape échoue.
4. Les ouvertures suivantes se font par double-clic sur l’exécutable. L’application Windows démarre directement sur **Mes données**. Elle n’installe aucun service d’arrière-plan.

Les dépendances ne sont pas encore verrouillées. Conservez le fichier Cargo.lock obtenu à la première compilation validée.

### Connecter les services dans la version Windows

| Service | Mise en place | Lecture et limites |
| --- | --- | --- |
| LWS | Roue dentée → API client LWS. Utilisez le numéro client sans le préfixe LWS-, la clé API de production et une IP autorisée dans LWS Panel. | À la connexion, sur demande puis toutes les 6 heures. La seule requête est GET /v1/hosting/0/list. La date fournie est celle de l’hébergement associé au domaine. |
| VPS Linux | Ajouter → Serveur VPS. Utilisez une adresse complète, un utilisateur de lecture et le port. Ouvrez la fiche et choisissez **Contrôler maintenant**, ou activez **Superviser**. | Contrôle sur demande ou toutes les 60 secondes après activation. Mémoire utilisée, occupation du disque racine, charge moyenne sur une minute et temps depuis le démarrage. |
| Nextcloud | Roue dentée → Nextcloud. Copiez l’URL WebDAV HTTPS complète du dossier et vérifiez son domaine. Saisissez l’identifiant et un mot de passe d’application dédié. | À la connexion, sur demande puis toutes les 5 minutes. Lecture du niveau ouvert, des dates de modification, tailles et quotas disponibles. Cliquez sur un dossier pour descendre et sur Retour pour remonter. |

**Échéances à vérifier.** Pour les VPS et le forfait Nextcloud, saisissez la date contractuelle du panneau LWS. Si l’hébergement et le domaine ont deux dates, créez deux fiches distinctes. Un domaine externe associé à un hébergement peut également apparaître dans la liste. La date API ne confirme pas l’expiration du domaine chez son bureau d’enregistrement. La mention **Auto** reste déclarative. L’application ne déclenche aucun paiement et ne prolonge aucun contrat.

**Synchronisation.** Les fiches manuelles sont prioritaires. L’API actualise les fiches déjà liées, signale celles absentes de sa dernière réponse et ne les supprime pas. Une modification du nom, du type ou de la date détache la fiche. Une fiche renommée ne bloque plus la réimportation du domaine d’origine. Utilisez un seul compte LWS par registre et une connexion Nextcloud par session. Les échéances se calculent en jours civils selon l’horloge du PC. Les relevés distants sont périodiques pendant l’ouverture de l’application. Une boîte de dialogue ouverte peut différer le contrôle suivant. Les mesures SSH de plus de 150 secondes sont indiquées comme anciennes.

**SSH.** Le client OpenSSH Windows doit être présent. Utilisez une clé par défaut ou l’agent OpenSSH et une clé d’hôte déjà vérifiée dans known_hosts. Si une empreinte change, contrôlez-la auprès de LWS. Les mots de passe interactifs, alias du fichier de configuration, bastions et commandes personnalisées ne sont pas pris en charge. Le contrôle appelle un script fixe de lecture sur Linux avec /proc, awk et df. Il n’exécute aucune commande saisie par l’utilisateur. Un échec d’accès ne prouve pas que le serveur est éteint.

**Nextcloud.** Exemple d’URL fictive pour un répertoire dédié — https://cloud.example/remote.php/dav/files/identifiant/Sauvegardes/. Le connecteur exige HTTPS sur le port 443, refuse les redirections et ne lit que les métadonnées du répertoire choisi. La limite est de 8 Mio par réponse. Si nécessaire, choisissez un sous-dossier. L’espace et les dates dépendent des propriétés WebDAV publiées. Une date récente ne prouve pas que la copie est complète ou restaurable. La création, la suppression et la restauration des sauvegardes ne sont pas incluses.

**Secrets.** Les formulaires de connexion ne sont disponibles que dans l’application compilée. La clé LWS et le mot de passe d’application Nextcloud ne sont pas enregistrés dans le registre. La session Rust les conserve en mémoire pour les lectures suivantes. Déconnectez le service dans les réglages ou fermez l’application. Les droits de votre clé chez le fournisseur peuvent être plus larges que les seules opérations de lecture prévues par cet outil.

## Vérifications techniques

- Les tests intégrés à Rust couvrent les arguments SSH, les mesures, le format des dates LWS, les chemins et les métadonnées WebDAV. Lancez **cargo test** depuis la racine du projet.
- Pour répéter les tests d’interface, utilisez un environnement de développement disposant de Node.js, de Playwright et de Microsoft Edge. Lancez **node tests/interface.cjs**. Le navigateur de test utilise un profil isolé et des réponses fictives pour les connecteurs.
- Avant usage quotidien, comparez chaque type d’échéance avec le panneau LWS, un relevé SSH avec un serveur de test et le dernier fichier visible avec le répertoire Nextcloud. Vérifiez également le comportement sans connexion et la réception des rappels dans l’agenda choisi.

## Références techniques

- [API client LWS et autorisation IP](https://aide.lws.fr/base/Espace-Client/Espace-Client/comment-utiliser-configurer-api-client-lws)
- [Liste des hébergements et domaines](https://api.lws.fr/fr/api-client/hosting/get-hosting-list)
- [Date d’échéance de référence dans LWS Panel](https://aide.lws.fr/base/Noms-de-domaine/Renouveler-un-nom-de-domaine/Noms-de-domaine-difference-date-expiration-lws-panel-whois)
- [Métadonnées WebDAV de Nextcloud](https://docs.nextcloud.com/server/stable/developer_manual/client_apis/WebDAV/basic.html)
- [Options OpenSSH](https://man.openbsd.org/ssh_config)
- [Prérequis Windows de Tauri](https://v2.tauri.app/start/prerequisites/)
