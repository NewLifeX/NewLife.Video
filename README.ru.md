# NewLife.Video - Библиотека видеокодеков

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
🌐 [English](README.md) | [简体中文](README.zh-CN.md) | [繁體中文](README.zh-TW.md) | [Español](README.es.md) | [Deutsch](README.de.md) | [日本語](README.ja.md) | [Français](README.fr.md) | [Português](README.pt.md) | [한국어](README.ko.md) | [العربية](README.ar.md)
<!-- lang:end -->

> Перевод может отставать от [английской версии](README.md).

Поддержка широкого спектра видеокодеков, форматов контейнеров, обработки кадров, потокового мультимедиа и адаптации IoT-видео.

Исходный код: https://github.com/NewLifeX/NewLife.Video  
NuGet: `NewLife.Video`  

## Возможности

### Движок кодеков
- Декодирование и кодирование H.264/H.265 (обёртка над конвейером FFmpeg, сквозная передача аппаратного кодировщика)
- MJPEG — кодек на чистом управляемом коде
- Декодирование и кодирование VP8/VP9/AV1 (обёртка над конвейером FFmpeg)
- Преобразование цветового пространства: YUV420P/NV12 ↔ RGB24/BGRA32 (BT.601)
- Адаптация заголовков чипов: Hisilicon/Dahua/Uniview
- Автоматическое определение, загрузка и кэширование среды выполнения FFmpeg
- API транскодирования в один клик: VideoTranscoder

### Форматы контейнеров
| Формат | Чтение | Запись | Примечания |
|------|:--:|:--:|------|
| MP4 (ISO BMFF) | ✅ | ✅ | Полная структура боксов ftyp/moov/mdat |
| FLV | ✅ | ✅ | Заголовок FLV + VideoTag |
| AVI (RIFF) | ✅ | ✅ | Полная структура avih/strh/strf/movi/idx1 |
| TS (MPEG-TS) | ✅ | ✅ | PAT/PMT + 188-байтовые пакеты TS |
| MKV/WebM (Matroska) | ✅ | ✅ | EBML/Segment/Tracks/Cluster/SimpleBlock |
| Необработанные видеокадры | ✅ | ✅ | YUV420P/NV12/RGB24 |
| fMP4/CMAF (сегментированный) | ❌ | ✅ | Fmp4SegmentWriter для прямой трансляции |

### Обработка кадров
Изменение размера, обрезка, поворот и отражение, настройка цвета, текстовый водяной знак, наложение метки времени, генерация миниатюр, обнаружение движения, изменение частоты кадров.

### Форматы изображений
- Вывод снимков: JPEG/BMP/TIFF/PNG/WebP/GIF/AVIF/HEIC через NewLife.Imaging
- Кодирование анимированного GIF на чистом управляемом коде (GIF 89a, собственная реализация сжатия LZW)
- Конвейер пакетного кодирования кадров: пакетный вывод нескольких кадров + сетка миниатюр

### Потоковое мультимедиа
- Пакетирование и депакетирование RTP: H.264 (RFC 6184), H.265 (RFC 7798)
- Клиент RTSP: OPTIONS/DESCRIBE/SETUP/PLAY/TEARDOWN, SDP, Basic/Digest, UDP и TCP interleaved, вывод полных кадров
- Демультиплексирование/мультиплексирование MPEG-PS: полезные нагрузки GB/T 28181 и JT/T 1078, PTS/DTS и фрагментация PES
- Отправка RTMP: рукопожатие + командный уровень AMF0 (connect/createStream/publish)
- Сегментация HLS: генерация плейлиста m3u8 + сегменты TS + автоматическая очистка
- JitterBuffer, видеоканал WebSocket
- Распределение потоков: hub с несколькими подписчиками, ограниченные очереди, восстановление по ключевому кадру и кэш параметров
- HTTP-FLV / WebSocket-FLV: лёгкие серверы с CORS, подключение с ключевого кадра и отключение медленных клиентов

### Потоковое воспроизведение
- Движок воспроизведения FfmpegPlayer: RTSP/RTMP/HLS/локальные файлы, сырые кадры выводятся через событие FrameDecoded
- fMP4 по WebSocket: Fmp4WebSocketStreamer для воспроизведения в браузере в реальном времени с задержкой 1–3 секунды
- Мост RTSP→WebSocket: RTSP-потоки камер воспроизводятся в браузере
- Управление несколькими камерами: пул соединений/автоматическое переподключение/мониторинг состояния CameraStreamManager (16+ каналов 1080p на процесс)
- Рендерер кадров на чистом управляемом коде: VideoFrameRenderer выводит буферы памяти BGRA32

### Адаптация IoT-видео
- ONVIF: обнаружение устройств WS-Discovery, получение URL медиапотока, управление PTZ, пограничное хранилище Profile G
- GB/T 28181: регистрация SIP/периодический сигнал, живое вещание по запросу (INVITE+SDP+RTP)
- Расписание записи: по таймеру + по событию
- Видеозаголовки чипов: Hisilicon/Dahua/Uniview

### Захват с устройств
- ScreenCapture: захват рабочего стола Windows DXGI / кроссплатформенный совместимый подход
- DirectShow / V4L2 / macOS AVFoundation — поддержка нескольких бэкендов

### Настольный клиент (NewLife.Video.Studio)
- Полнофункциональное настольное приложение Avalonia, охватывающее весь рабочий процесс захвата, воспроизведения, обработки, транскодирования и потоковой передачи
- Захват с камеры/экрана/устройства, просмотр информации о медиафайле, просмотр кадров
- Пакетная обработка, конвертация форматов, консоль FFmpeg, прямая трансляция HLS, управление PTZ ONVIF

## Пакеты
| Пакет | Описание |
|---|---|
| `NewLife.Video` | Основной пакет: управляемый код + системное обнаружение + интеграция с FFmpeg, без сторонних нативных двоичных файлов |
| `NewLife.Video.Native` | Необязательное обнаружение нативных библиотек и единая регистрация (libyuv/dav1d/libde265/libvpx/openh264) |
| `NewLife.Video.Codec.X265` | Необязательный пакет кодека x265 (HEVC); шаблон для других пакетов SDK производителей |
| `NewLife.Video.Codec.VVC` | Необязательный пакет кодека VVC (H.266): кодирование libvvenc, декодирование libvvdec/нативное |
| `NewLife.Video.Codec.AVS` | Необязательный пакет кодека AVS2/AVS3: libxavs2/libdavs2/libxavs3/libuavs3d |

## Документация

| Документ | Описание |
|------|------|
| [Требования](Doc/需求文档.md) | Видение проекта, ключевые цели и состав модулей |
| [Список функций](Doc/模块清单.md) | 119 функции с отслеживанием реализации, тестов и комментариев |
| [Матрица форматов](Doc/格式支持矩阵.md) | Поддержка кодеков/контейнеров: управляемые, системные, FFmpeg и нативные пакеты |
| [Архитектура](Doc/架构设计.md) | Слоистая архитектура, взаимодействие компонентов и ключевые проектные решения |
| [Анализ конкурентов](Doc/竞品分析报告.md) | Сравнение с конкурентами и отличия в обработке видео на .NET |
| [Эталон производительности](Doc/性能基准.md) | Измеренная пропускная способность и выделения памяти для конвертации пикселей, кодеков, контейнеров и RTP |
| [История изменений](Doc/ChangeLog.md) | История выпусков |

> 📖 Полная документация ведётся на китайском языке: [документы репозитория](Doc)

## Быстрый старт

```csharp
// 1. Используем встроенные кодеки
var factory = new VideoCodecFactory(); // Автоматически регистрирует MJPEG/H.264/H.265/VP8/VP9

// 2. Чтение и запись контейнеров
using var writer = VideoContainerFactory.CreateWriter("output.mp4");
writer.WriteMetadata(1920, 1080, VideoTypes.H264, 30);
writer.WriteFrame(new VPacket { Data = new Packet(h264Data), CodecType = VideoTypes.H264 });
// Dispose автоматически записывает полный файл

// 3. Конвейер обработки кадров
var pipeline = new VideoPipeline();
pipeline.Append(new FrameResizer(640, 480))
       .Append(new TimestampOverlay())
       .Append(new WatermarkOverlay("Camera-01"));

// 4. Потоковая отправка
var client = new RtmpClient("rtmp://server/live/stream");
await client.ConnectAsync();
await client.ConnectStreamAsync();
await client.CreateStreamAsync();
await client.PublishAsync();
await client.PushVideoAsync(new VPacket { Data = new Packet(avccData), CodecType = VideoTypes.H264 });

// 5. Обнаружение устройств ONVIF
var discovery = new OnvifDiscovery();
var devices = await discovery.DiscoverAsync();
```

## Философия архитектуры

**Чистый управляемый код + гибрид с FFmpeg**: простые операции (кодек MJPEG, преобразование YUV↔RGB, разбор контейнеров, обработка кадров) реализованы полностью на управляемом коде без зависимостей. Сложные кодеки (H.264/H.265) делегируются процессам FFmpeg.

**API уровня кадра**: не ограничивается транскодированием файлов — предоставляет покадровое декодирование/кодирование/обработку, что идеально подходит для потокового видео в реальном времени.

**IoT в приоритете**: глубокая интеграция с ONVIF, GB/T 28181 и заголовками IoT-чипов — решение создано для видеонаблюдения и сценариев IoT.

## Целевые платформы

`netstandard2.1` / `netstandard2.0` / `net461` / `net8.0` / `net10.0` / `net11.0` — совместимо с .NET Framework 4.6.1+, .NET Core 3.0+, .NET 5+ и Mono.

## Карта экосистемы

NewLife — это многоуровневая экосистема независимо версионируемых open-source проектов. Карта ниже дословно используется во всех репозиториях NewLife; каждый проект ссылается на свой репозиторий и свой основной пакет NuGet.

| Проект | Что делает | Загрузки |
| --- | --- | --- |
| **Базовый** | | |
| [NewLife.Core](https://github.com/NewLifeX/X) | Логирование, конфигурация, кэширование, сеть, сериализация, планирование и APM-трассировка. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Core?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Core) |
| [NewLife.XCode](https://github.com/NewLifeX/NewLife.XCode) | Промежуточное ПО данных: отдельные таблицы масштаба десятков миллиардов строк, автоматическое секционирование, разделение чтения и записи, более 10 баз данных. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.XCode?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.XCode) |
| [NewLife.Net](https://github.com/NewLifeX/NewLife.Net) | Высокопроизводительная сетевая библиотека: 1,77M pps / 14,5 Гбит/с на машину (TCP 1KB, 2026-10), 4M долгоживущих TCP-соединений. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Net?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Net) |
| [NewLife.Remoting](https://github.com/NewLifeX/NewLife.Remoting) | Протокольная связь и RPC-фреймворк для клиент-серверных приложений и IoT-устройств. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Remoting?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Remoting) |
| [NewLife.Agent](https://github.com/NewLifeX/NewLife.Agent) | Устанавливает .NET-приложения как демоны ОС: службы Windows и systemd в Linux. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Agent?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Agent) |
| [NewLife.Templates](https://github.com/NewLifeX/NewLife.Zero) | Шаблоны проектов `dotnet new` для консоли, web, API, службы, данных и IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Templates?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Templates) |
| **Данные и обмен сообщениями** | | |
| [NewLife.Redis](https://github.com/NewLifeX/NewLife.Redis) | Клиент Redis с микросекундной задержкой, миллионами операций в секунду и встроенными очередями сообщений. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Redis?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Redis) |
| [NewLife.RocketMQ](https://github.com/NewLifeX/NewLife.RocketMQ) | Полностью управляемый клиент RocketMQ для Apache RocketMQ и Alibaba Cloud Message Queue. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.RocketMQ?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.RocketMQ) |
| [NewLife.MQTT](https://github.com/NewLifeX/NewLife.MQTT) | Клиент и сервер MQTT, включая подключение к Alibaba Cloud IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.MQTT?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.MQTT) |
| [NewLife.NovaDb](https://github.com/NewLifeX/NewLife.NovaDb) | Гибридная база данных на C#: встроенная или сетевая, реляционная, временных рядов, очередь сообщений и KV в одном. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.NovaDb?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.NovaDb) |
| [NewLife.MySql](https://github.com/NewLifeX/NewLife.MySql) | Драйвер MySql и вспомогательный слой на основе стека данных NewLife. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.MySql?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.MySql) |
| [NewLife.TDengine](https://github.com/NewLifeX/NewLife.TDengine) | Полностью управляемый ADO.NET-драйвер TDengine с транспортами REST, WebSocket и нативного RPC, без нативных зависимостей. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.TDengine?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.TDengine) |
| [NewLife.Presto](https://github.com/NewLifeX/NewLife.Presto) | Чистый C#-драйвер ADO.NET для Presto/Trino без сторонних зависимостей, с интеграцией с XCode ORM. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Presto?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Presto) |
| **Web и распределённые системы** | | |
| [NewLife.Cube](https://github.com/NewLifeX/NewLife.Cube) | Фреймворк быстрой разработки админ-платформ: права, SSO, сервер OAuth и CRUD-скаффолдинг. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Cube?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Cube) |
| [NewLife.Cube.React](https://github.com/NewLifeX/NewLife.Cube.React) | Пример разделённого фронтенда для Cube: backend WebAPI со Swagger и клиенты React, Vue и Blazor. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Cube.React?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Cube.React) |
| [Stardust](https://github.com/NewLifeX/Stardust) | Распределённая сервисная платформа: управление узлами, APM, центр конфигурации, реестр и центр публикации. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Stardust?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Stardust) |
| [AntJob](https://github.com/NewLifeX/AntJob) | Распределённая платформа задач и планирования данных в реальном времени с секционированием, повторами и дозаполнением. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.AntJob?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.AntJob) |
| **AI и компьютерное зрение** | | |
| [NewLife.AI](https://github.com/NewLifeX/NewLife.AI) | Единый клиент для 46 поставщиков LLM плюс ChatAI — готовое веб-приложение для чата. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.AI?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.AI) |
| [NewLife.Imaging](https://github.com/NewLifeX/NewLife.Imaging) | Полностью управляемая основа для работы с изображениями: модель пикселей, контракты кодеков, рисование и метаданные без нативных зависимостей. | — |
| [NewLife.Vision](https://github.com/NewLifeX/NewLife.Vision) | Алгоритмы компьютерного зрения: OCR, штрихкоды, обнаружение объектов и распознавание лиц на базе NewLife.Imaging. | — |
| [NewLife.ML](https://github.com/NewLifeX/NewLife.ML) | Табличное машинное обучение для .NET: таблицы базы данных и листы Excel превращаются в готовые к развёртыванию модели прогнозирования и классификации. | — |
| **Промышленность и IoT** | | |
| [NewLife.IoT](https://github.com/NewLifeX/NewLife.IoT) | Стандартная библиотека IoT, определяющая контракты протоколов и абстракции устройств. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.IoT?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.IoT) |
| [NewLife.Modbus](https://github.com/NewLifeX/NewLife.Modbus) | Реализация Modbus TCP/RTU/ASCII поверх NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Modbus?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Modbus) |
| [NewLife.Siemens](https://github.com/NewLifeX/NewLife.Siemens) | Протокол Siemens PLC поверх NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Siemens?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Siemens) |
| [NewLife.Omron](https://github.com/NewLifeX/NewLife.Omron) | Протокол Omron PLC поверх NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Omron?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Omron) |
| [NewLife.Melsec](https://github.com/NewLifeX/NewLife.Melsec) | Протокол Mitsubishi Melsec PLC поверх NewLife.IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Melsec?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Melsec) |
| [NewLife.Schneider](https://github.com/NewLifeX/NewLife.Schneider) | Драйвер связи с ПЛК Schneider на основе Modbus TCP. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Schneider?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Schneider) |
| [NewLife.OPC](https://github.com/NewLifeX/NewLife.OPC) | Клиент OPC для доступа к промышленным данным. | — |
| [NewLife.BACnet](https://github.com/NewLifeX/NewLife.BACnet) | Стек протокола автоматизации зданий BACnet. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.BACnet?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.BACnet) |
| [NewLife.LoRa](https://github.com/NewLifeX/NewLife.LoRa) | Протокол LoRaWAN со сверхнизким энергопотреблением для дальней связи IoT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.LoRa?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.LoRa) |
| [ZeroIoT](https://github.com/NewLifeX/ZeroIoT) | Лёгкая open-source платформа IoT с управлением шлюзами и устройствами. | — |
| **Телематика транспорта** | | |
| [NewLife.JT808](https://github.com/NewLifeX/NewLife.JT808) | Протокол позиционирования транспорта JT/T 808: более 70 типов сообщений, 2011/2013/2019. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.JT808?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.JT808) |
| [NewLife.JT809](https://github.com/NewLifeX/NewLife.JT809) | Межплатформенный протокол JT/T 809 для органов управления транспортом. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.JT809?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.JT809) |
| [NewLife.JT1078](https://github.com/NewLifeX/NewLife.JT1078) | Автомобильное видео JT/T 1078: разбор RTP, ремультиплексирование в FLV/fMP4 и прямая трансляция. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.JT1078?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.JT1078) |
| **Прикладные компоненты** | | |
| [NewLife.Office](https://github.com/NewLifeX/NewLife.Office) | Один пакет для Excel, Word, PPT, PDF и более 15 форматов документов. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Office?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Office) |
| [NewLife.Audio](https://github.com/NewLifeX/NewLife.Audio) | Кроссплатформенное аудио: кодеки, ввод-вывод устройств, DSP, контейнеры и потоковая передача. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Audio?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Audio) |
| [NewLife.Video](https://github.com/NewLifeX/NewLife.Video) | Видеокодеки, форматы контейнеров, обработка кадров и потоковая передача. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Video?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Video) |
| [NewLife.Map](https://github.com/NewLifeX/NewLife.Map) | Единый интерфейс к Baidu, AMap, Tencent и Tianditu с геокодированием и преобразованием координат. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Map?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Map) |
| [NewLife.IP](https://github.com/NewLifeX/NewLife.IP) | Геолокация IPv4 с офлайн-базой, отображаемой в память, и онлайн-API как резервом. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.IP?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.IP) |
| [NewLife.Holiday](https://github.com/NewLifeX/NewLife.Holiday) | Библиотека определения китайских праздников и переносов рабочих дней со встроенными данными по годам и поддержкой лунных праздников, полностью офлайн. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.Holiday?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.Holiday) |
| **Инструменты и продукты** | | |
| [CrazyCoder](https://github.com/NewLifeX/XCoder) | Инструменты разработчика: сеть, последовательный порт, шифрование, регулярные выражения, Modbus и MQTT. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.XCoder?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.XCoder) |
| [NewLife.UnitTest](https://github.com/NewLifeX/NewLife.UnitTest) | Расширения для модульных тестов: базовые классы, тесты на основе данных и поддержка внедрения зависимостей. | [![NuGet](https://img.shields.io/nuget/dt/NewLife.UnitTest?style=flat-square&logo=nuget&label=downloads)](https://www.nuget.org/packages/NewLife.UnitTest) |
| [GitCandy](https://github.com/NewLifeX/GitCandy) | Самостоятельно размещаемая система управления исходным кодом Git. | — |
| [LuckyClover](https://github.com/NewLifeX/LuckyClover) | Автоматически устанавливает подходящую среду выполнения .NET при запуске на старом хосте. | — |

> Бейджи показывают основной пакет каждого проекта; пакеты тем, расширений и сателлитов перечислены на соответствующих страницах NuGet. Более 30 пакетов, не перечисленных здесь (FTP, расширения Office, драйверы протоколов и другие), доступны в [организации NewLifeX](https://github.com/NewLifeX) и на [newlifex.com](https://newlifex.com).

## Лицензия

MIT License

## Команда

<img src="https://newlifex.com/logo.png" width="48" align="right" alt="NewLife" />

Команда NewLife основана в 2002 году и более двух десятилетий работает в экосистеме .NET и IoT, поддерживает около 100 проектов с открытым кодом (44 из них — основные) и предлагает интегрированные программно-аппаратные решения для энергетики, логистики, здравоохранения, промышленной автоматизации и интернет-отрасли. Мы следуем девизу «в учении нет старших — мастерство приносит уважение».

Open-source компоненты скачали <!--nuget-total:start-->6.48M<!--nuget-total:end--> раз с NuGet (по всей экосистеме, по состоянию на 2026-10).

Сайт: https://newlifex.com · Организация open source: https://github.com/NewLifeX

<details>
<summary>Официальный аккаунт WeChat: 智能大石头 (отсканируйте, чтобы подписаться)</summary>

![智能大石头](https://newlifex.com/stone.jpg)

</details>
