# Sécurité et confidentialité

## Ce qui reste sur le poste

Le registre est enregistré en clair dans `%LOCALAPPDATA%\S-view\Registre`. Les noms, offres, dates, hôtes, chemins des fichiers surveillés, ports et comptes SSH peuvent apparaître dans un export. Ne saisissez jamais un secret dans le nom ou la description d’un service. Conservez les fichiers JSON et ICS dans un dossier privé.

Les clés API et les mots de passe d’application ne sont pas écrits dans le registre. Si « Mémoriser dans le coffre de Windows » reste coché, ils sont confiés au Gestionnaire d’identification de Windows, chiffrés pour votre compte et liés à l’adresse saisie. Sinon, S-view les garde en mémoire jusqu’à la fermeture. « Oublier l’accès » les retire de l’ordinateur. Un programme lancé sous votre compte Windows peut lire ce coffre : verrouillez votre session. La consultation SSH utilise le client OpenSSH local avec authentification par clé et vérification stricte de la clé d’hôte. Vérifiez chaque empreinte auprès de l’administrateur avant toute première connexion.

Avant de saisir le mot de passe d’application Nextcloud, contrôlez soigneusement le domaine de l’adresse HTTPS. La vérification des sites ouvre leur page publique sans envoyer d’identifiant. Utilisez des comptes à droits limités. Les mesures SSH, la lecture LWS et la vérification des sites consultent seulement. Deux pages agissent sur vos services : **Terminal**, avec tous les droits du compte SSH choisi, et **Cloud**, qui peut envoyer, renommer, supprimer et partager. Chaque suppression et chaque lien public demandent une confirmation. S-view n’enregistre ni ce qui est tapé dans le terminal, ni son affichage. Gardez un compte sans droits pour les mesures et réservez un compte puissant au terminal. La suppression d’une fiche concerne uniquement le registre du poste.

## Mot de passe de S-view

Le mot de passe est facultatif et n’est jamais enregistré. Il est dérivé avec PBKDF2-SHA256 (300 000 tours) et ouvre une clé aléatoire. Cette clé chiffre les accès Nextcloud et LWS placés dans le coffre de Windows (AES-256 et HMAC-SHA256). Supprimer le fichier verrou.json ne donne donc pas accès à ces secrets. Le registre des fiches (noms, adresses, chemins de clés) n’est pas chiffré : protégez aussi votre session Windows. Pendant un verrouillage, les services restent surveillés et les terminaux ouverts restent connectés.

## Mises à jour

Le client utilise l’API publique de GitHub via HTTPS. Les requêtes de mise à jour transmettent l’adresse IP réseau et une identification de la version de S-view. Elles n’incluent ni le registre, ni les identifiants LWS ou Nextcloud. Décochez la recherche automatique pour limiter les requêtes aux vérifications manuelles.

Les brouillons, préversions et numéros inférieurs ou égaux sont exclus. Le client vérifie le dépôt, la destination des redirections HTTPS, le nom du fichier, sa taille maximale de 64 Mio, son empreinte SHA-256 annoncée par GitHub et ses métadonnées Windows. Le fichier est contrôlé une seconde fois avant son exécution. L’autorisation d’installation à la fermeture mémorise l’identifiant numérique du dépôt. Un changement de cet identifiant bloque l’installation automatique.

Le programme d’installation est dépourvu de signature Authenticode. L’empreinte fournie par GitHub protège l’intégrité du téléchargement. Un compte de publication compromis peut publier un nouveau fichier avec sa propre empreinte. Activez l’authentification à deux facteurs pour les mainteneurs, protégez les balises de version et limitez les personnes habilitées à modifier les workflows. Avant une diffusion plus large, envisagez une signature d’éditeur indépendante.

## Signalement

Contactez le propriétaire du dépôt par un canal privé. Indiquez la version de S-view, le comportement constaté et les étapes de reproduction avec des données fictives. Évitez de publier une capture non masquée, des journaux d’accès, un registre ou une clé.
