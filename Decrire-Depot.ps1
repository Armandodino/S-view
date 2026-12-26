# Exécuter sur le poste du propriétaire après création du dépôt.
$ErrorActionPreference = 'Stop'
$repo = 'Armandodino/S-view'
$description = "S-view pour Windows suit les échéances des abonnements LWS, affiche les indicateurs des serveurs Linux par SSH et permet de consulter les sauvegardes Nextcloud. Interface en français, registre local et mises à jour via GitHub Releases."
$topics = 'windows,winforms,csharp,dotnet-framework,ssh,nextcloud,webdav,lws,server-monitoring,subscriptions,backup-monitoring,github-actions'.Split(',')
$identity = gh api user --jq .login
if ($LASTEXITCODE -ne 0 -or $identity -ine 'Armandodino') { throw 'Connectez GitHub CLI au compte Armandodino.' }
$options = @('repo','edit',$repo,'--description',$description)
foreach ($topic in $topics) { $options += @('--add-topic',$topic) }
& gh @options
if ($LASTEXITCODE -ne 0) { throw 'Description du dépôt non enregistrée' }
Write-Output "Description et thèmes enregistrés pour $repo."
