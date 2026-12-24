# XRatio

[![GitHub](https://img.shields.io/badge/GitHub-Mac--Cipher-blue?style=for-the-badge&logo=github)](https://github.com/Mac-Cipher/XRatio)
![Plateforme](https://img.shields.io/badge/Plateforme-Windows%20%7C%20Linux-brightgreen?style=for-the-badge)
![Langage](https://img.shields.io/badge/Langage-C%23-purple?style=for-the-badge&logo=c-sharp)
![Interface](https://img.shields.io/badge/UI-Avalonia-8B5CF6?style=for-the-badge)
![Licence](https://img.shields.io/badge/Licence-GPL--3.0-green?style=for-the-badge)

XRatio est une application desktop tout-en-un pour piloter les ratios annoncés aux trackers BitTorrent. Elle réunit deux moteurs clairement séparés dans une interface Avalonia native, dense et conçue pour un usage quotidien :

- **Interception** : un proxy local HTTP/HTTPS inspiré de [RatioGhost](https://github.com/ratioghost/ratioghost) se place entre votre client torrent et le tracker, modifie les valeurs upload/download envoyées dans les annonces pour que le ratio annoncé puisse rester stable ou augmenter, sans toucher aux fichiers ni au trafic pair-à-pair.
- **Simulation** : un moteur autonome inspiré de [RatioMaster.NET](https://github.com/NikolayIT/RatioMaster.NET) lit un fichier `.torrent` et envoie des annonces contrôlées avec le profil client, les vitesses, la progression et les compteurs choisis ; il ne transfère pas les vrais fichiers du torrent.

[Site web et démo interactive](https://xratio.vercel.app/)

<p align="center">
  <img src="docs/screenshots/overview-dim-theme.png" alt="Vue d’ensemble actuelle de XRatio en français" width="1000">
</p>

<p align="center">
  <a href="https://github.com/Mac-Cipher/XRatio/releases/latest"><strong>Télécharger la dernière version Windows ou Linux</strong></a>
  ·
  <a href="README.md">Read this page in English</a>
</p>

XRatio est écrit en C#/.NET 10 et fonctionne sous Windows et Linux x64. Le code reste compilable sous macOS, sans validation sur ce système.

## Installer et configurer un client torrent

### Installer XRatio

Sous Linux x64, téléchargez l’archive `linux-x64.tar.gz` et suivez [LINUX.md](LINUX.md). Sous Windows :

1. Téléchargez directement `XRatio.exe` depuis [Releases](https://github.com/Mac-Cipher/XRatio/releases).
2. Lancez `XRatio.exe` : il est autonome et ne nécessite ni extraction ni installation séparée de .NET.
3. Vérifiez que l’en-tête indique le proxy local sur `127.0.0.1:3773`.
4. Laissez les simulations arrêtées, sauf si vous souhaitez lancer volontairement une session torrent contrôlée séparée.

Sous Windows, XRatio vérifie la release officielle au démarrage, puis toutes les 6 heures. Lorsqu’une version packagée plus récente est disponible, il télécharge `XRatio.exe` et son SHA-256 publié, vérifie les deux, ferme XRatio, remplace l’exécutable actif, supprime l’ancien et relance la nouvelle version. Les réglages de `%APPDATA%\XRatio` sont conservés. Une exécution de développement ne se remplace pas automatiquement ; la page de release reste accessible.

### Configurer qBittorrent

Les mêmes options existent dans la plupart des clients compatibles avec un proxy HTTP. Arrêtez les torrents actifs avant de modifier la configuration.

1. Ouvrez **Outils > Options > Connexion > Serveur proxy**.
2. Choisissez **HTTP**, indiquez l’hôte `127.0.0.1` et le port `3773`.
3. Activez **Utiliser le proxy pour les communications BitTorrent** et **Résoudre les noms d’hôtes via le proxy**.
4. Laissez **Utiliser le proxy pour les connexions pair-à-pair** désactivé. XRatio ne traite que les annonces des trackers ; les données et connexions pair-à-pair gardent le chemin normal du client.
5. Appliquez les réglages, puis démarrez ou forcez la mise à jour d’une annonce.
6. Utilisez **Interception** et **Activité** dans XRatio pour vérifier l’annonce et ses compteurs.

Pour les trackers HTTPS, ouvrez **Plateforme** dans XRatio et approuvez explicitement la CA d’installation avant d’activer l’interception HTTPS. L’interception HTTP fonctionne sans cette étape. Les trackers HTTPS sont interceptés quel que soit leur port. Tant que la CA n’est pas approuvée, leurs annonces sont bloquées : vos vraies statistiques ne sont jamais envoyées et une alerte s’affiche dans la vue d’ensemble.

Exemple de configuration qBittorrent :

<p align="center">
  <img src="assets/qbittorrent-proxy-settings.png" alt="Configuration du proxy qBittorrent pour XRatio" width="760">
</p>

## Interface

- **Vue d’ensemble** : vérifiez si le proxy fonctionne, le nombre de torrents suivis, les simulations actives et l’upload annoncé.
- **Interception** : comparez upload/download et ratio originaux et annoncés, peers, statut et dernière annonce pour chaque torrent.
- **Simulation** : chargez un `.torrent`, choisissez le tracker et le profil client, réglez vitesses et progression, choisissez éventuellement **Minuteur (minutes)** dans **Arrêter**, puis envoyez des annonces contrôlées sans transférer de fichiers.
- **Activité** : lisez les événements du proxy et des simulations au fil de leur arrivée.
- **Réglages** : changez la langue, le thème, l’icône de notification, les règles de ratio, la journalisation, l’autostart et les mises à jour.
- **Plateforme** : gérez le démarrage et la zone de notification, puis approuvez ou retirez la CA locale pour l’interception HTTPS des trackers.

Les simulations configurées et leurs compteurs sont enregistrés dans `%APPDATA%\XRatio\simulations.json` et restaurés à l’arrêt : une session reprend là où elle s’était arrêtée. Le mot de passe proxy n’est jamais persisté.

## Mode Interception

1. Lancez XRatio; le proxy local écoute par défaut sur `127.0.0.1:3773`.
2. Dans votre client torrent, configurez un proxy **HTTP** sur cette adresse et activez la résolution des noms d’hôtes via le proxy.
3. Appliquez le proxy aux communications avec les trackers, pas aux connexions pair-à-pair.
4. Ajustez les règles dans **Réglages** puis utilisez **Interception** et **Activité** pour vérifier les annonces.

L’interception HTTPS reste bloquée tant que vous n’avez pas explicitement approuvé la CA de cette installation dans **Plateforme** et dans Windows. XRatio échoue en mode fermé si cette confiance manque.

## Mode Simulation

1. Ouvrez **Simulation** et cliquez sur **Choisir un torrent**.
2. Choisissez un tracker HTTP/HTTPS contenu dans le torrent.
3. Sélectionnez l’un des 17 profils clients et réglez les vitesses, la progression initiale et la variation.
4. Cliquez sur **Ajouter la session** : aucun réseau n’est encore utilisé.
5. Dans **Arrêter**, choisissez **Minuteur (minutes)** et indiquez la durée souhaitée, ou laissez **Jamais** pour garder l’arrêt manuel.
6. Sélectionnez la session puis cliquez sur **Démarrer** pour envoyer `started`; **Mise à jour manuelle** force une annonce, **Arrêter** envoie `stopped`.

Le lecteur `.torrent` est borné à 16 Mio, calcule le SHA-1 sur les octets exacts du dictionnaire `info` et accepte les torrents mono/multifichiers. Le transport conserve la validation TLS du système; il ne reprend pas le contournement de certificat de l’ancien RatioMaster.

## Compiler et tester

Prérequis : .NET SDK `10.0.302`.

```powershell
dotnet restore .\XRatio.slnx
dotnet build .\XRatio.slnx -c Release --disable-build-servers -m:1
dotnet test .\tests-dotnet\XRatio.Core.Tests\XRatio.Core.Tests.csproj -c Release
dotnet test .\tests-dotnet\XRatio.Proxy.Tests\XRatio.Proxy.Tests.csproj -c Release
dotnet test .\tests-dotnet\XRatio.Desktop.Tests\XRatio.Desktop.Tests.csproj -c Release
dotnet run --project .\src\XRatio.Desktop\XRatio.Desktop.csproj
```

Les tests qui lancent le qBittorrent installé sont opt-in :

```powershell
$env:XRATIO_RUN_QBITTORRENT_SMOKE='1'
dotnet test .\tests-dotnet\XRatio.Desktop.Tests\XRatio.Desktop.Tests.csproj -c Release
```

Ils utilisent un profil temporaire isolé. Ne les activez pas pendant une session qBittorrent importante.

## Package Windows

```powershell
.\scripts\package-win-x64.ps1
.\scripts\smoke-win-x64.ps1
```

Le package autonome est créé dans `artifacts\win-x64`, puis archivé dans `artifacts\XRatio-dotnet-win-x64.zip` avec checksums, licence et attributions.

`.\scripts\release.ps1 -NotesFile notes.md -Publish` teste, empaquette et publie les versions Windows et Linux depuis ce PC lorsque les machines hébergées sont indisponibles.

Les releases taguées sont signées Authenticode par la CI lorsque les deux secrets `XRATIO_CODESIGN_PFX_BASE64` et `XRATIO_CODESIGN_PFX_PASSWORD` sont configurés. Sans ces deux secrets, la CI produit un package non signé avec un avertissement ; si un seul secret est configuré, la compilation échoue. Pour signer un package local, fournissez un certificat de signature de code approuvé à `scripts\package-win-x64.ps1` avec `-SigningPfxPath` et `-SigningPfxPassword`. Pour vérifier et packager un tag existant sans remplacer les fichiers publiés, lancez manuellement Build and Release sur `master` avec ce tag dans `release_tag`.

## Architecture

- `src/XRatio.Core/Announcements` : réécriture et persistance inspirées de RatioGhost.
- `src/XRatio.Core/Torrents` : BEncode et métadonnées `.torrent`.
- `src/XRatio.Core/Simulation` : profils, compteurs, sessions, tracker et persistance.
- `src/XRatio.Proxy` : proxy HTTP/HTTPS asynchrone et journalisation masquée.
- `src/XRatio.Desktop` : interface Avalonia, tray, certificats et autostart.
- `tests-dotnet` : tests Core, Proxy et Desktop.

## Utilisation responsable et licence

Les trackers peuvent interdire la modification ou la simulation de statistiques. Utilisez XRatio uniquement sur des services et torrents pour lesquels vous êtes autorisé à le faire, conformément aux règles du tracker et à la loi applicable.

## Inspiration et provenance

Ce dépôt a été développé avec **OpenAI Codex**.

XRatio est une implémentation indépendante en .NET 10/Avalonia, inspirée par deux projets existants :

- **[RatioGhost](https://github.com/ratioghost/ratioghost)** : inspiration pour le workflow proxy/annonces, l’intégration locale, les certificats, le tray, le packaging et les limites de vérification.
- **[RatioMaster.NET](https://github.com/NikolayIT/RatioMaster.NET)** : inspiration pour le workflow de simulation `.torrent`, les sessions tracker, les profils clients, les compteurs, la variation de vitesse et le cycle de vie des annonces.

Le détail des attributions figure dans [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

XRatio est distribué sous GNU GPL v3. Voir [`license.txt`](license.txt) et [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md).
