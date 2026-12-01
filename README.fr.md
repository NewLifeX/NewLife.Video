# NewLife.Video - Bibliothèque de codecs vidéo

![GitHub top language](https://img.shields.io/github/languages/top/newlifex/NewLife.Video?logo=github)
![GitHub License](https://img.shields.io/github/license/NewLifeX/NewLife.Video?logo=github)
![NuGet Downloads](https://img.shields.io/nuget/dt/NewLife.Video?logo=nuget)
![NuGet](https://img.shields.io/nuget/v/NewLife.Video?logo=nuget)
![NuGet prerelease](https://img.shields.io/nuget/vpre/NewLife.Video?label=dev%20nuget&logo=nuget)
[![test](https://github.com/NewLifeX/NewLife.Video/actions/workflows/test.yml/badge.svg?branch=master)](https://github.com/NewLifeX/NewLife.Video/actions/workflows/test.yml)
![locales](https://img.shields.io/badge/locales-11-2ea44f?logo=dotnet)
![platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux%20%7C%20macOS%20%7C%20Android%20%7C%20iOS-blue)
![arch](https://img.shields.io/badge/arch-x64%20%7C%20arm64%20%7C%20loongarch64%20%7C%20riscv64%20%7C%20s390x-orange)
[![contributors](https://img.shields.io/github/contributors/NewLifeX/NewLife.Video?logo=github)](https://github.com/NewLifeX/NewLife.Video/graphs/contributors)

<!-- lang:start -->
🌐 [English](README.md) | [简体中文](README.zh-CN.md) | [繁體中文](README.zh-TW.md) | [Español](README.es.md) | [Deutsch](README.de.md) | [日本語](README.ja.md) | [Português](README.pt.md) | [Русский](README.ru.md) | [한국어](README.ko.md) | [العربية](README.ar.md)
<!-- lang:end -->

> Cette traduction peut être en retard sur la [version anglaise](README.md).

Prise en charge d'un large éventail de codecs vidéo, de formats de conteneurs, de traitement des trames, de diffusion en continu et d'adaptation vidéo IoT.

Source : https://github.com/NewLifeX/NewLife.Video  
NuGet : `NewLife.Video`  

## Fonctionnalités

### Moteur de codecs
- Décodage et encodage H.264/H.265 (encapsulation du pipe FFmpeg, passthrough de l'encodeur matériel)
- Codec MJPEG entièrement en code managé
- Décodage et encodage VP8/VP9/AV1 (encapsulation du pipe FFmpeg)
- Conversion d'espace colorimétrique : YUV420P/NV12 ↔ RGB24/BGRA32 (BT.601)
- Adaptation des en-têtes de puces : Hisilicon/Dahua/Uniview
- Détection automatique, téléchargement et mise en cache du runtime FFmpeg
- API de transcodage en un clic : VideoTranscoder

### Formats de conteneurs
| Format | Lecture | Écriture | Remarques |
|------|:--:|:--:|------|
| MP4 (ISO BMFF) | ✅ | ✅ | Structure de boîtes ftyp/moov/mdat complète |
| FLV | ✅ | ✅ | En-tête FLV + VideoTag |
| AVI (RIFF) | ✅ | ✅ | Structure avih/strh/strf/movi/idx1 complète |
| TS (MPEG-TS) | ✅ | ✅ | PAT/PMT + paquets TS de 188 octets |
| MKV/WebM (Matroska) | ✅ | ✅ | EBML/Segment/Tracks/Cluster/SimpleBlock |
| Trames vidéo brutes | ✅ | ✅ | YUV420P/NV12/RGB24 |
| fMP4/CMAF (segmenté) | ❌ | ✅ | Fmp4SegmentWriter pour la diffusion en direct |

### Traitement des trames
Redimensionnement, recadrage, rotation et miroir, ajustement des couleurs, filigrane texte, superposition d'horodatage, génération de vignettes, détection de mouvement, conversion de fréquence d'images.

### Formats d'images
- Sortie d'instantanés : JPEG/BMP/TIFF/PNG/WebP/GIF/AVIF/HEIC via NewLife.Imaging
- Encodage GIF animé entièrement en code managé (GIF 89a, compression LZW maison)
- Pipeline d'encodage par lots de trames : sortie par lots de plusieurs trames + vignettes en grille

### Diffusion en continu
- Paquétisation et dépaquétisation RTP : H.264 (RFC 6184), H.265 (RFC 7798)
- Client RTSP : OPTIONS/DESCRIBE/SETUP/PLAY/TEARDOWN, SDP, Basic/Digest, UDP et TCP interleaved, sortie de trames complètes
- Démultiplexage/multiplexage MPEG-PS : charges GB/T 28181 et JT/T 1078, PTS/DTS et fragmentation PES
- Push RTMP : poignée de main + couche de commandes AMF0 (connect/createStream/publish)
- Segmentation HLS : génération de playlist m3u8 + segments TS + nettoyage automatique
- JitterBuffer, canal vidéo WebSocket
- Distribution de flux : hub multi-abonnés, files bornées, récupération sur image clé et cache de paramètres
- HTTP-FLV / WebSocket-FLV : serveurs légers avec CORS, arrivée à partir d'une image clé et déconnexion des clients lents

### Lecture en continu
- Moteur de lecture FfmpegPlayer : RTSP/RTMP/HLS/fichiers locaux, trames brutes émises via l'événement FrameDecoded
- fMP4 sur WebSocket : Fmp4WebSocketStreamer pour une lecture temps réel dans le navigateur avec une latence de 1 à 3 secondes
- Passerelle RTSP→WebSocket : flux RTSP de caméras lus dans le navigateur
- Gestion multicaméra : pool de connexions, reconnexion automatique et supervision de santé de CameraStreamManager (plus de 16 canaux 1080p par processus)
- Afficheur de trames entièrement en code managé : VideoFrameRenderer produit des tampons mémoire BGRA32

### Adaptation vidéo IoT
- ONVIF : découverte d'appareils WS-Discovery, récupération des URL de flux Media, contrôle PTZ, stockage en périphérie Profile G
- GB/T 28181 : enregistrement et heartbeat SIP, direct à la demande (INVITE+SDP+RTP)
- Planification d'enregistrement : minuteur + déclenchement par événements
- En-têtes vidéo de puces : Hisilicon/Dahua/Uniview

### Capture depuis les appareils
- ScreenCapture : capture de bureau Windows DXGI / approche compatible multiplateforme
- Prise en charge multi-backend DirectShow / V4L2 / macOS AVFoundation

### Client de bureau (NewLife.Video.Studio)
- Application de bureau Avalonia complète couvrant tout le cycle de capture, de lecture, de traitement, de transcodage et de diffusion
- Capture caméra/écran/appareil, visualiseur d'informations média, navigateur de trames
- Traitement par lots, conversion de format, console FFmpeg, diffusion en direct HLS, contrôle PTZ ONVIF

## Paquets
| Paquet | Description |
|---|---|
| `NewLife.Video` | Paquet principal : code managé + détection native système + intégration FFmpeg, sans binaires natifs tiers |
| `NewLife.Video.Native` | Détection optionnelle des bibliothèques natives et enregistrement unifié (libyuv/dav1d/libde265/libvpx/openh264) |
| `NewLife.Video.Codec.X265` | Paquet codec x265 (HEVC) optionnel ; modèle pour les autres paquets SDK constructeurs |
| `NewLife.Video.Codec.VVC` | Paquet codec VVC (H.266) optionnel : encodage libvvenc, décodage libvvdec/natif |
| `NewLife.Video.Codec.AVS` | Paquet codec AVS2/AVS3 optionnel : libxavs2/libdavs2/libxavs3/libuavs3d |

## Documentation

| Document | Description |
|------|------|
| [Exigences](Doc/需求文档.md) | Vision du projet, objectifs principaux et découpage des modules |
| [Liste des fonctionnalités](Doc/模块清单.md) | 119 fonctionnalités suivies sur les axes implémentation, tests et commentaires |
| [Matrice des formats](Doc/格式支持矩阵.md) | Couverture des codecs/conteneurs via managé, système, FFmpeg et paquets natifs |
| [Architecture](Doc/架构设计.md) | Architecture en couches, interaction des composants et décisions de conception clés |
| [Analyse concurrentielle](Doc/竞品分析报告.md) | Comparaison concurrentielle et différenciation dans le traitement vidéo .NET |
| [Références de performance](Doc/性能基准.md) | Débit et allocations mesurés pour la conversion de pixels, les codecs, les conteneurs et RTP |
| [Journal des modifications](Doc/ChangeLog.md) | Historique des versions |

## Démarrage rapide

```csharp
// 1. Utiliser les codecs intégrés
var factory = new VideoCodecFactory(); // Enregistre automatiquement MJPEG/H.264/H.265/VP8/VP9

// 2. Lecture et écriture de conteneurs
using var writer = VideoContainerFactory.CreateWriter("output.mp4");
writer.WriteMetadata(1920, 1080, VideoTypes.H264, 30);
writer.WriteFrame(new VPacket { Data = new Packet(h264Data), CodecType = VideoTypes.H264 });
// Dispose écrit automatiquement le fichier complet

// 3. Pipeline de traitement des trames
var pipeline = new VideoPipeline();
pipeline.Append(new FrameResizer(640, 480))
       .Append(new TimestampOverlay())
       .Append(new WatermarkOverlay("Camera-01"));

// 4. Push de diffusion
var client = new RtmpClient("rtmp://server/live/stream");
await client.ConnectAsync();
await client.ConnectStreamAsync();
await client.CreateStreamAsync();
await client.PublishAsync();
await client.PushVideoAsync(new VPacket { Data = new Packet(avccData), CodecType = VideoTypes.H264 });

// 5. Découverte d'appareils ONVIF
var discovery = new OnvifDiscovery();
var devices = await discovery.DiscoverAsync();
```

## Philosophie d'architecture

**Code managé pur + hybride FFmpeg** : les opérations simples (codec MJPEG, conversion YUV↔RGB, analyse de conteneurs, traitement des trames) sont des implémentations entièrement managées et sans dépendance. Les codecs complexes (H.264/H.265) délèguent le travail à des processus FFmpeg.

**API au niveau de la trame** : pas limitée au transcodage de fichiers — elle fournit des capacités de décodage, d'encodage et de traitement trame par trame, idéales pour les flux vidéo temps réel.

**L'IoT d'abord** : intégration poussée avec ONVIF, GB/T 28181 et les en-têtes de puces IoT — conçue pour la vidéosurveillance et les scénarios IoT.

## Frameworks cibles

`netstandard2.1` / `netstandard2.0` / `net461` / `net8.0` / `net10.0` / `net11.0` — compatible avec .NET Framework 4.6.1+, .NET Core 3.0+, .NET 5+ et Mono.

## Carte de l'écosystème

NewLife est un écosystème en couches de projets open source versionnés indépendamment. La carte ci-dessous est reprise à l'identique par tous les dépôts NewLife ; chaque projet renvoie à son dépôt et à son paquet NuGet principal.

| Projet | Rôle | Téléchargements |
| --- | --- | --- |
| **Fondation** | | |
| [NewLife.Core](https://github.com/NewLifeX/X) | Journalisation, configuration, cache, réseau, sérialisation, ordonnancement et traçage APM. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Core?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Core) |
| [NewLife.XCode](https://github.com/NewLifeX/NewLife.XCode) | Intergiciel de données : tables uniques à l'échelle de dizaines de milliards, partitionnement automatique, séparation lecture/écriture et plus de 10 bases de données. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.XCode?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.XCode) |
| [NewLife.Net](https://github.com/NewLifeX/NewLife.Net) | Bibliothèque réseau hautes performances : 1,77 M pps / 14,5 Gbps sur une machine (TCP 1KB, 2026-10), 4 M connexions TCP persistantes. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Net?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Net) |
| [NewLife.Remoting](https://github.com/NewLifeX/NewLife.Remoting) | Communication protocolaire et framework RPC pour applications client/serveur et appareils IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Remoting?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Remoting) |
| [NewLife.Agent](https://github.com/NewLifeX/NewLife.Agent) | Installe des applications .NET comme démons système : services Windows et systemd Linux. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Agent?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Agent) |
| [NewLife.Templates](https://github.com/NewLifeX/NewLife.Zero) | Modèles de projet `dotnet new` pour console, web, API, service, données et IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Templates?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Templates) |
| **Données et messagerie** | | |
| [NewLife.Redis](https://github.com/NewLifeX/NewLife.Redis) | Client Redis avec une latence en microsecondes, des millions d'opérations/s et des files de messages intégrées. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Redis?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Redis) |
| [NewLife.RocketMQ](https://github.com/NewLifeX/NewLife.RocketMQ) | Client RocketMQ entièrement managé pour Apache RocketMQ et Alibaba Cloud Message Queue. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.RocketMQ?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.RocketMQ) |
| [NewLife.MQTT](https://github.com/NewLifeX/NewLife.MQTT) | Client et serveur MQTT, y compris la connectivité Alibaba Cloud IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.MQTT?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.MQTT) |
| [NewLife.NovaDb](https://github.com/NewLifeX/NewLife.NovaDb) | Base de données hybride en C# : embarquée ou en réseau, relationnelle, séries temporelles, file de messages et KV réunis. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.NovaDb?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.NovaDb) |
| [NewLife.MySql](https://github.com/NewLifeX/NewLife.MySql) | Pilote et couche d'assistance MySql construits sur la pile de données NewLife. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.MySql?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.MySql) |
| [NewLife.TDengine](https://github.com/NewLifeX/NewLife.TDengine) | Pilote ADO.NET TDengine entièrement managé, avec transports REST, WebSocket et RPC natif, sans dépendance native. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.TDengine?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.TDengine) |
| [NewLife.Presto](https://github.com/NewLifeX/NewLife.Presto) | Pilote ADO.NET Presto/Trino en C# pur, sans dépendance tierce et avec intégration à XCode ORM. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Presto?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Presto) |
| **Web et distribué** | | |
| [NewLife.Cube](https://github.com/NewLifeX/NewLife.Cube) | Framework rapide de plateforme d'administration : permissions, SSO, serveur OAuth et échafaudage CRUD. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Cube?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Cube) |
| [NewLife.Cube.React](https://github.com/NewLifeX/NewLife.Cube.React) | Exemple découplé pour Cube : backend WebAPI avec Swagger et clients React, Vue et Blazor. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Cube.React?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Cube.React) |
| [Stardust](https://github.com/NewLifeX/Stardust) | Plateforme de services distribués : gestion des nœuds, APM, centre de configuration, registre et centre de publication. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Stardust?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Stardust) |
| [AntJob](https://github.com/NewLifeX/AntJob) | Plateforme de tâches distribuées et d'ordonnancement de données en temps réel avec partitionnement, reprises et backfill. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.AntJob?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.AntJob) |
| **IA et vision** | | |
| [NewLife.AI](https://github.com/NewLifeX/NewLife.AI) | Client unifié pour 46 fournisseurs de LLM, plus ChatAI, une application web de chat prête à l'emploi. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.AI?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.AI) |
| [NewLife.Imaging](https://github.com/NewLifeX/NewLife.Imaging) | Base d'imagerie entièrement managée : modèle de pixels, contrats de codec, dessin et métadonnées sans dépendance native. | — |
| [NewLife.Vision](https://github.com/NewLifeX/NewLife.Vision) | Algorithmes de vision : OCR, codes-barres, détection d'objets et reconnaissance faciale au-dessus de NewLife.Imaging. | — |
| [NewLife.ML](https://github.com/NewLifeX/NewLife.ML) | Apprentissage automatique tabulaire pour .NET : transformez des tables de base de données et des feuilles Excel en modèles de prévision et de classification déployables. | — |
| **Industriel et IoT** | | |
| [NewLife.IoT](https://github.com/NewLifeX/NewLife.IoT) | Bibliothèque standard IoT définissant les contrats de protocole et les abstractions d'appareils. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.IoT?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.IoT) |
| [NewLife.Modbus](https://github.com/NewLifeX/NewLife.Modbus) | Implémentation Modbus TCP/RTU/ASCII au-dessus de NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Modbus?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Modbus) |
| [NewLife.Siemens](https://github.com/NewLifeX/NewLife.Siemens) | Protocole pour automate Siemens au-dessus de NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Siemens?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Siemens) |
| [NewLife.Omron](https://github.com/NewLifeX/NewLife.Omron) | Protocole pour automate Omron au-dessus de NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Omron?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Omron) |
| [NewLife.Melsec](https://github.com/NewLifeX/NewLife.Melsec) | Protocole pour automate Mitsubishi Melsec au-dessus de NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Melsec?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Melsec) |
| [NewLife.Schneider](https://github.com/NewLifeX/NewLife.Schneider) | Pilote de communication pour automates Schneider basé sur Modbus TCP. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Schneider?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Schneider) |
| [NewLife.OPC](https://github.com/NewLifeX/NewLife.OPC) | Client OPC pour l'accès aux données industrielles. | — |
| [NewLife.BACnet](https://github.com/NewLifeX/NewLife.BACnet) | Pile de protocoles BACnet pour l'automatisation des bâtiments. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.BACnet?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.BACnet) |
| [NewLife.LoRa](https://github.com/NewLifeX/NewLife.LoRa) | Protocole LoRaWAN à très faible consommation pour la connectivité IoT longue portée. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.LoRa?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.LoRa) |
| [ZeroIoT](https://github.com/NewLifeX/ZeroIoT) | Plateforme IoT open source légère avec gestion des passerelles et des appareils. | — |
| **Télématique embarquée** | | |
| [NewLife.JT808](https://github.com/NewLifeX/NewLife.JT808) | Protocole de positionnement de véhicules JT/T 808 : plus de 70 corps de message, 2011/2013/2019. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.JT808?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.JT808) |
| [NewLife.JT809](https://github.com/NewLifeX/NewLife.JT809) | Protocole plateforme à plateforme JT/T 809 pour les autorités de transport. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.JT809?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.JT809) |
| [NewLife.JT1078](https://github.com/NewLifeX/NewLife.JT1078) | Vidéo embarquée JT/T 1078 : analyse RTP, remuxage FLV/fMP4 et diffusion en direct. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.JT1078?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.JT1078) |
| **Composants métier** | | |
| [NewLife.Office](https://github.com/NewLifeX/NewLife.Office) | Un seul paquet pour Excel, Word, PPT, PDF et plus de 15 formats de documents. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Office?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Office) |
| [NewLife.Audio](https://github.com/NewLifeX/NewLife.Audio) | Audio multiplateforme : codecs, E/S d'appareils, DSP, conteneurs et streaming. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Audio?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Audio) |
| [NewLife.Video](https://github.com/NewLifeX/NewLife.Video) | Codecs vidéo, formats de conteneurs, traitement des images et streaming. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Video?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Video) |
| [NewLife.Map](https://github.com/NewLifeX/NewLife.Map) | Interface unifiée pour Baidu, AMap, Tencent et Tianditu avec géocodage et conversion de coordonnées. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Map?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Map) |
| [NewLife.IP](https://github.com/NewLifeX/NewLife.IP) | Géolocalisation IPv4 avec une base de données hors ligne mappée en mémoire et une API en ligne en secours. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.IP?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.IP) |
| [NewLife.Holiday](https://github.com/NewLifeX/NewLife.Holiday) | Bibliothèque d'identification des jours fériés chinois et des jours de compensation, avec données annuelles intégrées et prise en charge des fêtes lunaires, entièrement hors ligne. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Holiday?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Holiday) |
| **Outils et produits** | | |
| [CrazyCoder](https://github.com/NewLifeX/XCoder) | Boîte à outils du développeur : réseau, port série, cryptographie, regex, Modbus et MQTT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.XCoder?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.XCoder) |
| [NewLife.UnitTest](https://github.com/NewLifeX/NewLife.UnitTest) | Extensions pour tests unitaires : classes de base, tests pilotés par les données et aides à l'injection de dépendances. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.UnitTest?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.UnitTest) |
| [GitCandy](https://github.com/NewLifeX/GitCandy) | Système de gestion de code source Git auto-hébergé. | — |
| [LuckyClover](https://github.com/NewLifeX/LuckyClover) | Installe automatiquement le runtime .NET correspondant lorsqu'il est lancé depuis un hôte plus ancien. | — |

> Les badges indiquent le paquet principal de chaque projet ; les paquets de thèmes, d'extensions et satellites sont répertoriés sur leurs pages NuGet. Les plus de 30 paquets non listés ici (FTP, extensions Office, pilotes de protocoles, etc.) sont disponibles dans l'[organisation NewLifeX](https://github.com/NewLifeX) et sur [newlifex.com](https://newlifex.com).

## Licence

MIT License

## Équipe

<img src="https://newlifex.com/logo.png" width="48" align="right" alt="NewLife" />

NewLife a été fondée en 2002 et œuvre depuis plus de deux décennies dans l'écosystème .NET et IoT, maintient près de 100 projets open source (dont 44 principaux) et fournit des solutions matérielles et logicielles intégrées aux secteurs de l'énergie, de la logistique, de la santé, du contrôle industriel et d'Internet. Notre devise : « l'apprentissage ne connaît pas l'ancienneté — celui qui maîtrise devient maître ».

Les composants open source ont été téléchargés <!--nuget-total:start-->6.48M<!--nuget-total:end--> fois depuis NuGet (à l'échelle de l'écosystème, en date de 2026-10).

Site web : https://newlifex.com · Organisation open source : https://github.com/NewLifeX

<details>
<summary>Compte officiel WeChat : 智能大石头 (scannez pour suivre)</summary>

![智能大石头](https://newlifex.com/stone.jpg)

</details>
