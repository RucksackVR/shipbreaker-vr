using System.Collections.Generic;

namespace ShipbreakerVR.Launcher
{
    // French, Italian, Chinese (simplified), Spanish and Portuguese (Brazil) for every English text of the launcher, keyed by the English text as the
    // code has it (values as {0}, {1}, …). Machine translations: a native speaker should read them over.
    internal static class Translations
    {
        public static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            ["Left alone for safety: {0} is a link to another place."] = new[]
            {
                "Laissé intact par sécurité : {0} est un lien vers un autre emplacement.",
                "Non toccato per sicurezza: {0} è un collegamento a un'altra posizione.",
                "出于安全考虑未改动：{0} 是指向其他位置的链接。",
                "No se ha tocado por seguridad: {0} es un enlace a otro lugar.",
                "Não alterado por segurança: {0} é um link para outro local.",
            },
            ["Left alone for safety: {0} (someone else's settings)."] = new[]
            {
                "Laissé intact par sécurité : {0} (paramètres de quelqu'un d'autre).",
                "Non toccato per sicurezza: {0} (impostazioni di altri).",
                "出于安全考虑未改动：{0}（他人的设置）。",
                "No se ha tocado por seguridad: {0} (ajustes de otra persona).",
                "Não alterado por segurança: {0} (configurações de outra pessoa).",
            },
            ["Left alone for safety: folder {0}."] = new[]
            {
                "Laissé intact par sécurité : dossier {0}.",
                "Non toccato per sicurezza: cartella {0}.",
                "出于安全考虑未改动：文件夹 {0}。",
                "No se ha tocado por seguridad: carpeta {0}.",
                "Não alterado por segurança: pasta {0}.",
            },
            ["Not overwritten for safety: {0} (settings)."] = new[]
            {
                "Non écrasé par sécurité : {0} (paramètres).",
                "Non sovrascritto per sicurezza: {0} (impostazioni).",
                "出于安全考虑未覆盖：{0}（设置）。",
                "No se ha sobrescrito por seguridad: {0} (ajustes).",
                "Não substituído por segurança: {0} (configurações).",
            },
            ["An interrupted run could not be undone completely. The backup is in {0}. Please close the game and other programs and try again."] = new[]
            {
                "Une opération interrompue n'a pas pu être entièrement annulée. La sauvegarde se trouve dans {0}. Veuillez fermer le jeu et les autres programmes, puis réessayer.",
                "Un'operazione interrotta non è stata annullata del tutto. Il backup si trova in {0}. Chiudi il gioco e gli altri programmi e riprova.",
                "一次中断的操作未能完全撤销。备份位于 {0}。请关闭游戏和其他程序后重试。",
                "Una operación interrumpida no se ha podido deshacer del todo. La copia de seguridad está en {0}. Cierra el juego y otros programas y vuelve a intentarlo.",
                "Uma operação interrompida não pôde ser totalmente desfeita. O backup está em {0}. Feche o jogo e outros programas e tente novamente.",
            },
            ["no game folder"] = new[]
            {
                "aucun dossier de jeu",
                "nessuna cartella del gioco",
                "没有游戏文件夹",
                "ninguna carpeta del juego",
                "nenhuma pasta do jogo",
            },
            ["a whole drive"] = new[]
            {
                "un lecteur entier",
                "un'intera unità",
                "整个驱动器",
                "una unidad entera",
                "uma unidade inteira",
            },
            ["a Windows folder"] = new[]
            {
                "un dossier Windows",
                "una cartella di Windows",
                "Windows 文件夹",
                "una carpeta de Windows",
                "uma pasta do Windows",
            },
            ["not a game's own folder"] = new[]
            {
                "pas le propre dossier d'un jeu",
                "non è la cartella di un gioco",
                "不是游戏自己的文件夹",
                "no es la carpeta propia de un juego",
                "não é a pasta própria de um jogo",
            },
            ["not a plain path inside the game folder"] = new[]
            {
                "pas un simple chemin dans le dossier du jeu",
                "non è un semplice percorso nella cartella del gioco",
                "不是游戏文件夹内的普通路径",
                "no es una ruta sencilla dentro de la carpeta del juego",
                "não é um caminho simples dentro da pasta do jogo",
            },
            ["not one of the mod's places"] = new[]
            {
                "pas un emplacement du mod",
                "non è una posizione della mod",
                "不是模组的位置",
                "no es un lugar del mod",
                "não é um local do mod",
            },
            ["outside the game folder"] = new[]
            {
                "en dehors du dossier du jeu",
                "fuori dalla cartella del gioco",
                "在游戏文件夹之外",
                "fuera de la carpeta del juego",
                "fora da pasta do jogo",
            },
            ["'{0}' is a link to another place"] = new[]
            {
                "« {0} » est un lien vers un autre emplacement",
                "'{0}' è un collegamento a un'altra posizione",
                "“{0}”是指向其他位置的链接",
                "«{0}» es un enlace a otro lugar",
                "\"{0}\" é um link para outro local",
            },
            ["Left alone for safety: {0} ({1})."] = new[]
            {
                "Laissé intact par sécurité : {0} ({1}).",
                "Non toccato per sicurezza: {0} ({1}).",
                "出于安全考虑未改动：{0}（{1}）。",
                "No se ha tocado por seguridad: {0} ({1}).",
                "Não alterado por segurança: {0} ({1}).",
            },
            ["Repository {0} was not found."] = new[]
            {
                "Le dépôt {0} est introuvable.",
                "Il repository {0} non è stato trovato.",
                "未找到仓库 {0}。",
                "No se ha encontrado el repositorio {0}.",
                "O repositório {0} não foi encontrado.",
            },
            ["GitHub allows no more requests right now (hourly limit). Please try again later."] = new[]
            {
                "GitHub n'accepte plus de requêtes pour le moment (limite horaire). Veuillez réessayer plus tard.",
                "GitHub al momento non accetta altre richieste (limite orario). Riprova più tardi.",
                "GitHub 暂时不再接受更多请求（已达每小时上限）。请稍后再试。",
                "GitHub no admite más consultas por ahora (límite por hora). Vuelve a intentarlo más tarde.",
                "O GitHub não aceita mais solicitações no momento (limite por hora). Tente novamente mais tarde.",
            },
            ["The download is incomplete. Please try again."] = new[]
            {
                "Le téléchargement est incomplet. Veuillez réessayer.",
                "Il download è incompleto. Riprova.",
                "下载不完整。请重试。",
                "La descarga está incompleta. Vuelve a intentarlo.",
                "O download está incompleto. Tente novamente.",
            },
            ["The downloaded file is damaged (checksum mismatch)."] = new[]
            {
                "Le fichier téléchargé est endommagé (somme de contrôle incorrecte).",
                "Il file scaricato è danneggiato (checksum non corrispondente).",
                "下载的文件已损坏（校验和不符）。",
                "El archivo descargado está dañado (la suma de comprobación no coincide).",
                "O arquivo baixado está corrompido (a soma de verificação não confere).",
            },
            ["ShipbreakerVR – installation record"] = new[]
            {
                "ShipbreakerVR – journal d'installation",
                "ShipbreakerVR – registro di installazione",
                "ShipbreakerVR – 安装记录",
                "ShipbreakerVR – registro de instalación",
                "ShipbreakerVR – registro de instalação",
            },
            ["This file was written by the ShipbreakerVR launcher. Please do not delete it: the launcher reads the details from"] = new[]
            {
                "Ce fichier a été créé par le launcher ShipbreakerVR. Merci de ne pas le supprimer : le launcher lit les informations dans",
                "Questo file è stato creato dal launcher di ShipbreakerVR. Non eliminarlo: il launcher legge i dati da",
                "此文件由 ShipbreakerVR 启动器创建。请勿删除：启动器从",
                "Este archivo lo ha creado el launcher de ShipbreakerVR. No lo borres: el launcher lee los datos de",
                "Este arquivo foi criado pelo launcher do ShipbreakerVR. Não o exclua: o launcher lê os dados de",
            },
            ["{0} (same content), so even after a new download it knows what to update and remove."] = new[]
            {
                "{0} (même contenu) ; ainsi, même après un nouveau téléchargement, il sait ce qu'il faut mettre à jour et supprimer.",
                "{0} (stesso contenuto), così anche dopo un nuovo download sa cosa aggiornare e rimuovere.",
                "{0}（内容相同）读取这些信息，因此即使重新下载，它也知道要更新和删除哪些内容。",
                "{0} (mismo contenido), así que incluso tras una nueva descarga sabe qué actualizar y quitar.",
                "{0} (mesmo conteúdo), assim, mesmo depois de um novo download, ele sabe o que atualizar e remover.",
            },
            ["Version:            {0}"] = new[]
            {
                "Version :            {0}",
                "Versione:           {0}",
                "版本：              {0}",
                "Versión:            {0}",
                "Versão:             {0}",
            },
            ["Installed on:       {0}"] = new[]
            {
                "Installé le :        {0}",
                "Installata il:      {0}",
                "安装时间：          {0}",
                "Instalado el:       {0}",
                "Instalado em:       {0}",
            },
            ["Source:             {0}"] = new[]
            {
                "Source :             {0}",
                "Origine:            {0}",
                "来源：              {0}",
                "Origen:             {0}",
                "Origem:             {0}",
            },
            ["Launcher version:   {0}"] = new[]
            {
                "Version du launcher : {0}",
                "Versione launcher:  {0}",
                "启动器版本：        {0}",
                "Versión del launcher: {0}",
                "Versão do launcher: {0}",
            },
            ["Game folder:        {0}"] = new[]
            {
                "Dossier du jeu :     {0}",
                "Cartella del gioco: {0}",
                "游戏文件夹：        {0}",
                "Carpeta del juego:  {0}",
                "Pasta do jogo:      {0}",
            },
            ["Poster folder:      {0}"] = new[]
            {
                "Dossier d'affiches : {0}",
                "Cartella poster:    {0}",
                "海报文件夹：        {0}",
                "Carpeta de pósteres: {0}",
                "Pasta de pôsteres:  {0}",
            },
            ["BepInEx there before:   {0}"] = new[]
            {
                "BepInEx déjà présent :   {0}",
                "BepInEx già presente:   {0}",
                "BepInEx 之前已存在：   {0}",
                "BepInEx ya presente:     {0}",
                "BepInEx já existia:      {0}",
            },
            ["Always kept when updating or uninstalling:"] = new[]
            {
                "Toujours conservés lors d'une mise à jour ou d'une désinstallation :",
                "Sempre conservati durante l'aggiornamento e la disinstallazione:",
                "更新或卸载时始终保留：",
                "Siempre se conservan al actualizar o desinstalar:",
                "Sempre mantidos ao atualizar ou desinstalar:",
            },
            ["  - settings:       BepInEx\\config (the file {0} is only deleted when asked)"] = new[]
            {
                "  - paramètres :     BepInEx\\config (le fichier {0} n'est supprimé que sur demande)",
                "  - impostazioni:   BepInEx\\config (il file {0} viene eliminato solo su richiesta)",
                "  - 设置：          BepInEx\\config（文件 {0} 仅在要求时删除）",
                "  - ajustes:        BepInEx\\config (el archivo {0} solo se borra si se pide)",
                "  - configurações:  BepInEx\\config (o arquivo {0} só é excluído se você pedir)",
            },
            ["  - own posters:    {0}"] = new[]
            {
                "  - vos affiches :   {0}",
                "  - i tuoi poster:  {0}",
                "  - 自定义海报：    {0}",
                "  - tus pósteres:   {0}",
                "  - seus pôsteres:  {0}",
            },
            ["  - save games:     not in the game folder, but in %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive"] = new[]
            {
                "  - sauvegardes :    pas dans le dossier du jeu, mais dans %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive",
                "  - salvataggi:     non nella cartella del gioco, ma in %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive",
                "  - 存档：          不在游戏文件夹中，而在 %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive",
                "  - partidas guardadas: no están en la carpeta del juego, sino en %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive",
                "  - jogos salvos:   não ficam na pasta do jogo, e sim em %USERPROFILE%\\AppData\\LocalLow\\Blackbird Interactive",
            },
            ["Uninstall: \"Uninstall\" in the launcher. By hand: quit the game and delete the files listed below, the folder"] = new[]
            {
                "Désinstaller : « Désinstaller » dans le launcher. À la main : quitter le jeu et supprimer les fichiers listés ci-dessous, le dossier",
                "Disinstallare: \"Disinstalla\" nel launcher. A mano: chiudi il gioco ed elimina i file elencati qui sotto, la cartella",
                "卸载：在启动器中点击“卸载”。手动卸载：退出游戏，删除下面列出的文件、文件夹",
                "Desinstalar: «Desinstalar» en el launcher. A mano: cierra el juego y borra los archivos indicados abajo, la carpeta",
                "Desinstalar: \"Desinstalar\" no launcher. Manualmente: feche o jogo e exclua os arquivos listados abaixo, a pasta",
            },
            ["{0}, this file and {1}."] = new[]
            {
                "{0}, ce fichier et {1}.",
                "{0}, questo file e {1}.",
                "{0}、此文件以及 {1}。",
                "{0}, este archivo y {1}.",
                "{0}, este arquivo e {1}.",
            },
            ["Installed files ({0}), with size and SHA-256:"] = new[]
            {
                "Fichiers installés ({0}), avec taille et SHA-256 :",
                "File installati ({0}), con dimensione e SHA-256:",
                "已安装的文件（{0} 个），含大小和 SHA-256：",
                "Archivos instalados ({0}), con tamaño y SHA-256:",
                "Arquivos instalados ({0}), com tamanho e SHA-256:",
            },
            ["History:"] = new[]
            {
                "Historique :",
                "Cronologia:",
                "历史记录：",
                "Historial:",
                "Histórico:",
            },
            ["Hardspace: Shipbreaker is a trademark of Blackbird Interactive. ShipbreakerVR is an unofficial fan mod and is not affiliated with, endorsed or reviewed by Blackbird Interactive."] = new[]
            {
                "Hardspace: Shipbreaker est une marque de Blackbird Interactive. ShipbreakerVR est un mod de fan non officiel ; il n'est ni affilié à Blackbird Interactive, ni soutenu ou vérifié par elle.",
                "Hardspace: Shipbreaker è un marchio di Blackbird Interactive. ShipbreakerVR è una mod non ufficiale creata da fan; non è affiliata a Blackbird Interactive né sostenuta o verificata da essa.",
                "Hardspace: Shipbreaker 是 Blackbird Interactive 的商标。ShipbreakerVR 是非官方的粉丝模组，与 Blackbird Interactive 无关，也未获其认可或审核。",
                "Hardspace: Shipbreaker es una marca de Blackbird Interactive. ShipbreakerVR es un mod no oficial hecho por fans y no está afiliado a Blackbird Interactive ni respaldado o revisado por ella.",
                "Hardspace: Shipbreaker é uma marca comercial da Blackbird Interactive. ShipbreakerVR é um mod não oficial feito por fãs e não é afiliado, endossado nem revisado pela Blackbird Interactive.",
            },
            ["ShipbreakerVR (mod and launcher)"] = new[]
            {
                "ShipbreakerVR (mod et launcher)",
                "ShipbreakerVR (mod e launcher)",
                "ShipbreakerVR（模组和启动器）",
                "ShipbreakerVR (mod y launcher)",
                "ShipbreakerVR (mod e launcher)",
            },
            ["License (MIT)"] = new[]
            {
                "Licence (MIT)",
                "Licenza (MIT)",
                "许可证（MIT）",
                "Licencia (MIT)",
                "Licença (MIT)",
            },
            ["Disclaimer"] = new[]
            {
                "Clause de non-responsabilité",
                "Esclusione di responsabilità",
                "免责声明",
                "Exención de responsabilidad",
                "Isenção de responsabilidade",
            },
            ["Trademark notice"] = new[]
            {
                "Mention de marque",
                "Nota sul marchio",
                "商标声明",
                "Aviso de marca",
                "Aviso de marca comercial",
            },
            ["Built into the launcher"] = new[]
            {
                "Intégré au launcher",
                "Incluso nel launcher",
                "启动器内置",
                "Incluido en el launcher",
                "Incluído no launcher",
            },
            ["Rajdhani typeface (SIL OFL 1.1)"] = new[]
            {
                "Police Rajdhani (SIL OFL 1.1)",
                "Carattere Rajdhani (SIL OFL 1.1)",
                "Rajdhani 字体（SIL OFL 1.1）",
                "Tipografía Rajdhani (SIL OFL 1.1)",
                "Fonte Rajdhani (SIL OFL 1.1)",
            },
            ["Installed with the mod"] = new[]
            {
                "Installé avec le mod",
                "Installato con la mod",
                "随模组安装",
                "Instalado con el mod",
                "Instalado com o mod",
            },
            ["Third-party components overview"] = new[]
            {
                "Aperçu des composants tiers",
                "Panoramica dei componenti di terze parti",
                "第三方组件概览",
                "Resumen de componentes de terceros",
                "Visão geral dos componentes de terceiros",
            },
            ["ShipbreakerVR by Raicuparta"] = new[]
            {
                "ShipbreakerVR de Raicuparta",
                "ShipbreakerVR di Raicuparta",
                "ShipbreakerVR（Raicuparta 制作）",
                "ShipbreakerVR de Raicuparta",
                "ShipbreakerVR de Raicuparta",
            },
            ["Licenses and disclaimer"] = new[]
            {
                "Licences et clause de non-responsabilité",
                "Licenze ed esclusione di responsabilità",
                "许可证和免责声明",
                "Licencias y exención de responsabilidad",
                "Licenças e isenção de responsabilidade",
            },
            ["Close"] = new[]
            {
                "Fermer",
                "Chiudi",
                "关闭",
                "Cerrar",
                "Fechar",
            },
            ["Open the license folder in the game folder"] = new[]
            {
                "Ouvrir le dossier des licences dans le dossier du jeu",
                "Apri la cartella delle licenze nella cartella del gioco",
                "打开游戏文件夹中的许可证文件夹",
                "Abrir la carpeta de licencias en la carpeta del juego",
                "Abrir a pasta de licenças na pasta do jogo",
            },
            ["Please read before the first installation. The mod is an unofficial, free hobby project; you use it at your own risk."] = new[]
            {
                "À lire avant la première installation. Le mod est un projet amateur gratuit et non officiel ; vous l'utilisez à vos propres risques.",
                "Da leggere prima della prima installazione. La mod è un progetto amatoriale gratuito e non ufficiale; la usi a tuo rischio.",
                "首次安装前请阅读。本模组是非官方的免费业余项目，使用风险由你自行承担。",
                "Léelo antes de la primera instalación. El mod es un proyecto de aficionados, gratuito y no oficial; lo usas bajo tu propia responsabilidad.",
                "Leia antes da primeira instalação. O mod é um projeto amador, gratuito e não oficial; você o usa por sua conta e risco.",
            },
            ["Cancel"] = new[]
            {
                "Annuler",
                "Annulla",
                "取消",
                "Cancelar",
                "Cancelar",
            },
            ["Read and agreed"] = new[]
            {
                "Lu et accepté",
                "Letto e accettato",
                "已阅读并同意",
                "Leído y aceptado",
                "Li e concordo",
            },
            ["Found {0} versions."] = new[]
            {
                "{0} versions trouvées.",
                "{0} versioni trovate.",
                "找到 {0} 个版本。",
                "Se han encontrado {0} versiones.",
                "{0} versões encontradas.",
            },
            ["Update launcher"] = new[]
            {
                "Mettre à jour le launcher",
                "Aggiorna il launcher",
                "更新启动器",
                "Actualizar el launcher",
                "Atualizar o launcher",
            },
            ["Update now"] = new[]
            {
                "Mettre à jour",
                "Aggiorna ora",
                "立即更新",
                "Actualizar ahora",
                "Atualizar agora",
            },
            ["Game"] = new[]
            {
                "Jeu",
                "Gioco",
                "游戏",
                "Juego",
                "Jogo",
            },
            ["Start game"] = new[]
            {
                "Lancer le jeu",
                "Avvia il gioco",
                "启动游戏",
                "Iniciar el juego",
                "Iniciar o jogo",
            },
            ["Find automatically"] = new[]
            {
                "Rechercher automatiquement",
                "Cerca automaticamente",
                "自动查找",
                "Buscar automáticamente",
                "Procurar automaticamente",
            },
            ["Choose folder …"] = new[]
            {
                "Choisir un dossier…",
                "Scegli cartella…",
                "选择文件夹…",
                "Elegir carpeta…",
                "Escolher pasta…",
            },
            ["Version"] = new[]
            {
                "Version",
                "Versione",
                "版本",
                "Versión",
                "Versão",
            },
            ["Show test versions"] = new[]
            {
                "Afficher les versions de test",
                "Mostra versioni di prova",
                "显示测试版本",
                "Mostrar versiones de prueba",
                "Mostrar versões de teste",
            },
            ["Release notes"] = new[]
            {
                "Notes de version",
                "Note di rilascio",
                "版本说明",
                "Notas de la versión",
                "Notas da versão",
            },
            ["Install"] = new[]
            {
                "Installer",
                "Installa",
                "安装",
                "Instalar",
                "Instalar",
            },
            ["Uninstall …"] = new[]
            {
                "Désinstaller…",
                "Disinstalla…",
                "卸载…",
                "Desinstalar…",
                "Desinstalar…",
            },
            ["Install ZIP file …"] = new[]
            {
                "Installer un fichier ZIP…",
                "Installa file ZIP…",
                "安装 ZIP 文件…",
                "Instalar archivo ZIP…",
                "Instalar arquivo ZIP…",
            },
            ["Refresh"] = new[]
            {
                "Actualiser",
                "Ricarica",
                "刷新",
                "Actualizar lista",
                "Recarregar",
            },
            ["Refresh: look at the game folder and GitHub for versions again"] = new[]
            {
                "Actualiser : examiner à nouveau le dossier du jeu et chercher des versions sur GitHub",
                "Ricarica: controlla di nuovo la cartella del gioco e le versioni su GitHub",
                "刷新：重新检查游戏文件夹并在 GitHub 上查找版本",
                "Actualizar lista: volver a revisar la carpeta del juego y buscar versiones en GitHub",
                "Recarregar: verificar de novo a pasta do jogo e procurar versões no GitHub",
            },
            ["Settings, own posters and save games are kept when updating or uninstalling."] = new[]
            {
                "Les paramètres, vos affiches et vos sauvegardes sont conservés lors d'une mise à jour ou d'une désinstallation.",
                "Impostazioni, i tuoi poster e i salvataggi vengono conservati durante l'aggiornamento e la disinstallazione.",
                "更新或卸载时会保留设置、自定义海报和存档。",
                "Los ajustes, tus pósteres y tus partidas guardadas se conservan al actualizar o desinstalar.",
                "As configurações, seus pôsteres e os jogos salvos são mantidos ao atualizar ou desinstalar.",
            },
            ["Own posters in the station"] = new[]
            {
                "Vos affiches dans la station",
                "I tuoi poster nella stazione",
                "空间站里的自定义海报",
                "Tus pósteres en la estación",
                "Seus pôsteres na estação",
            },
            ["Open folder"] = new[]
            {
                "Ouvrir le dossier",
                "Apri cartella",
                "打开文件夹",
                "Abrir carpeta",
                "Abrir pasta",
            },
            ["Choose another folder …"] = new[]
            {
                "Choisir un autre dossier…",
                "Scegli un'altra cartella…",
                "选择其他文件夹…",
                "Elegir otra carpeta…",
                "Escolher outra pasta…",
            },
            ["Create desktop shortcut"] = new[]
            {
                "Créer un raccourci",
                "Crea collegamento",
                "创建桌面快捷方式",
                "Crear acceso directo",
                "Criar atalho",
            },
            ["Default folder"] = new[]
            {
                "Dossier par défaut",
                "Cartella predefinita",
                "默认文件夹",
                "Carpeta predeterminada",
                "Pasta padrão",
            },
            ["Put pictures (PNG or JPG) in there; they show up on the station's posters after the next game start."] = new[]
            {
                "Déposez-y des images (PNG ou JPG) ; elles apparaîtront sur les affiches de la station au prochain lancement du jeu.",
                "Metti lì le immagini (PNG o JPG): appariranno sui poster della stazione al prossimo avvio del gioco.",
                "把图片（PNG 或 JPG）放进去，下次启动游戏后会显示在空间站的海报上。",
                "Pon ahí imágenes (PNG o JPG); aparecerán en los pósteres de la estación la próxima vez que inicies el juego.",
                "Coloque imagens (PNG ou JPG) nela; elas aparecem nos pôsteres da estação na próxima vez que você iniciar o jogo.",
            },
            ["The launcher is changing files in the game folder right now. Please wait a moment until it has finished."] = new[]
            {
                "Le launcher modifie en ce moment des fichiers dans le dossier du jeu. Veuillez patienter jusqu'à la fin.",
                "Il launcher sta modificando i file nella cartella del gioco. Attendi un momento che finisca.",
                "启动器正在修改游戏文件夹中的文件。请稍候，等待其完成。",
                "El launcher está modificando archivos en la carpeta del juego. Espera un momento hasta que termine.",
                "O launcher está alterando arquivos na pasta do jogo agora. Aguarde um momento até terminar.",
            },
            ["Launcher updated to {0}."] = new[]
            {
                "Launcher mis à jour en {0}.",
                "Launcher aggiornato alla {0}.",
                "启动器已更新到 {0}。",
                "Launcher actualizado a {0}.",
                "Launcher atualizado para {0}.",
            },
            ["An earlier run was interrupted. Once the game is closed, the launcher puts the game folder back as it was before (Refresh)."] = new[]
            {
                "Une opération précédente a été interrompue. Dès que le jeu sera fermé, le launcher remettra le dossier du jeu dans son état antérieur (Actualiser).",
                "Un'operazione precedente è stata interrotta. Appena il gioco è chiuso, il launcher riporta la cartella del gioco com'era prima (Ricarica).",
                "之前的一次操作被中断。游戏关闭后，启动器会把游戏文件夹恢复到之前的状态（刷新）。",
                "Una operación anterior se interrumpió. Cuando el juego esté cerrado, el launcher dejará la carpeta del juego como estaba (Actualizar lista).",
                "Uma operação anterior foi interrompida. Quando o jogo for fechado, o launcher restaurará a pasta do jogo ao estado anterior (Recarregar).",
            },
            ["An earlier run of the launcher was interrupted, the game folder is only half changed.\nPut it back now as it was before that run? (Recommended. Otherwise the launcher does it before its next change.)"] = new[]
            {
                "Une opération précédente du launcher a été interrompue, le dossier du jeu n'est modifié qu'à moitié.\nLe remettre maintenant dans l'état d'avant ? (Recommandé. Sinon, le launcher le fera avant sa prochaine modification.)",
                "Un'operazione precedente del launcher è stata interrotta, la cartella del gioco è modificata solo a metà.\nRipristinarla ora com'era prima? (Consigliato. Altrimenti il launcher lo farà prima della prossima modifica.)",
                "启动器之前的一次操作被中断，游戏文件夹只改了一半。\n现在把它恢复到那次操作之前的状态吗？（推荐。否则启动器会在下一次修改前恢复。）",
                "Una operación anterior del launcher se interrumpió y la carpeta del juego quedó cambiada a medias.\n¿Dejarla ahora como estaba antes? (Recomendado. Si no, el launcher lo hará antes de su próximo cambio.)",
                "Uma operação anterior do launcher foi interrompida e a pasta do jogo ficou alterada pela metade.\nRestaurá-la agora ao estado anterior? (Recomendado. Caso contrário, o launcher fará isso antes da próxima alteração.)",
            },
            ["Put back: {0} interrupted run(s) undone."] = new[]
            {
                "Restauré : {0} opération(s) interrompue(s) annulée(s).",
                "Ripristinato: {0} operazione/i interrotta/e annullata/e.",
                "已恢复：撤销了 {0} 次中断的操作。",
                "Restaurado: se han deshecho {0} operación(es) interrumpida(s).",
                "Restaurado: {0} operação(ões) interrompida(s) desfeita(s).",
            },
            ["The game was not found. Please choose the game folder by hand (the folder with Shipbreaker.exe)."] = new[]
            {
                "Le jeu est introuvable. Veuillez choisir le dossier du jeu à la main (le dossier contenant Shipbreaker.exe).",
                "Gioco non trovato. Scegli a mano la cartella del gioco (quella con Shipbreaker.exe).",
                "未找到游戏。请手动选择游戏文件夹（包含 Shipbreaker.exe 的文件夹）。",
                "No se ha encontrado el juego. Elige a mano la carpeta del juego (la que contiene Shipbreaker.exe).",
                "O jogo não foi encontrado. Escolha a pasta do jogo manualmente (a pasta com o Shipbreaker.exe).",
            },
            ["Found {0} game folders, using the first."] = new[]
            {
                "{0} dossiers de jeu trouvés, le premier est utilisé.",
                "Trovate {0} cartelle del gioco, uso la prima.",
                "找到 {0} 个游戏文件夹，使用第一个。",
                "Se han encontrado {0} carpetas del juego; se usa la primera.",
                "{0} pastas do jogo encontradas; usando a primeira.",
            },
            ["Choose the folder of Hardspace: Shipbreaker (with Shipbreaker.exe)"] = new[]
            {
                "Choisissez le dossier de Hardspace: Shipbreaker (avec Shipbreaker.exe)",
                "Scegli la cartella di Hardspace: Shipbreaker (con Shipbreaker.exe)",
                "选择 Hardspace: Shipbreaker 的文件夹（包含 Shipbreaker.exe）",
                "Elige la carpeta de Hardspace: Shipbreaker (con Shipbreaker.exe)",
                "Escolha a pasta do Hardspace: Shipbreaker (com o Shipbreaker.exe)",
            },
            ["The Xbox / Game Pass version cannot be modded."] = new[]
            {
                "La version Xbox / Game Pass ne prend pas en charge les mods.",
                "La versione Xbox / Game Pass non supporta le mod.",
                "Xbox / Game Pass 版本无法安装模组。",
                "La versión de Xbox / Game Pass no se puede modificar con mods.",
                "A versão do Xbox / Game Pass não aceita mods.",
            },
            ["This folder does not hold Hardspace: Shipbreaker (Shipbreaker.exe is missing)."] = new[]
            {
                "Ce dossier ne contient pas Hardspace: Shipbreaker (Shipbreaker.exe est absent).",
                "Questa cartella non contiene Hardspace: Shipbreaker (manca Shipbreaker.exe).",
                "此文件夹中没有 Hardspace: Shipbreaker（缺少 Shipbreaker.exe）。",
                "Esta carpeta no contiene Hardspace: Shipbreaker (falta Shipbreaker.exe).",
                "Esta pasta não contém o Hardspace: Shipbreaker (falta o Shipbreaker.exe).",
            },
            ["This folder is inside Windows, a system folder, or is a whole drive or a user folder. For safety the launcher installs nothing there."] = new[]
            {
                "Ce dossier se trouve dans Windows ou dans un dossier système, ou bien c'est un lecteur entier ou un dossier utilisateur. Par sécurité, le launcher n'y installe rien.",
                "Questa cartella si trova in Windows o in una cartella di sistema, oppure è un'intera unità o una cartella utente. Per sicurezza il launcher non vi installa nulla.",
                "此文件夹位于 Windows 或系统文件夹内，或者是整个驱动器或用户文件夹。为安全起见，启动器不会在此安装任何内容。",
                "Esta carpeta está dentro de Windows o de una carpeta del sistema, o es una unidad entera o una carpeta de usuario. Por seguridad, el launcher no instala nada ahí.",
                "Esta pasta fica dentro do Windows ou de uma pasta do sistema, ou então é uma unidade inteira ou uma pasta de usuário. Por segurança, o launcher não instala nada nela.",
            },
            ["Game folder: {0}"] = new[]
            {
                "Dossier du jeu : {0}",
                "Cartella del gioco: {0}",
                "游戏文件夹：{0}",
                "Carpeta del juego: {0}",
                "Pasta do jogo: {0}",
            },
            ["Game not found – please choose its folder."] = new[]
            {
                "Jeu introuvable – veuillez choisir son dossier.",
                "Gioco non trovato – scegli la sua cartella.",
                "未找到游戏——请选择其文件夹。",
                "Juego no encontrado: elige su carpeta.",
                "Jogo não encontrado – escolha a pasta dele.",
            },
            ["Not installed"] = new[]
            {
                "Non installé",
                "Non installata",
                "未安装",
                "No instalado",
                "Não instalado",
            },
            ["Installed: "] = new[]
            {
                "Installé : ",
                "Installata: ",
                "已安装：",
                "Instalado: ",
                "Instalado: ",
            },
            ["  (installed by hand)"] = new[]
            {
                "  (installé à la main)",
                "  (installata a mano)",
                "  （手动安装）",
                "  (instalado a mano)",
                "  (instalado manualmente)",
            },
            ["There is a developer build in BepInEx\\scripts (ShipbreakerVR.dll). It loads in addition; the launcher leaves it alone."] = new[]
            {
                "Il y a une version de développement dans BepInEx\\scripts (ShipbreakerVR.dll). Elle est chargée en plus ; le launcher n'y touche pas.",
                "In BepInEx\\scripts c'è una versione di sviluppo (ShipbreakerVR.dll). Viene caricata in aggiunta; il launcher non la tocca.",
                "BepInEx\\scripts 中有一个开发版本（ShipbreakerVR.dll）。它会额外加载；启动器不会改动它。",
                "Hay una versión de desarrollo en BepInEx\\scripts (ShipbreakerVR.dll). Se carga además; el launcher no la toca.",
                "Há uma versão de desenvolvimento em BepInEx\\scripts (ShipbreakerVR.dll). Ela também é carregada; o launcher não mexe nela.",
            },
            ["An earlier run of the launcher was interrupted, the game folder is only half changed. The launcher puts it back as it was before it changes anything (or right away: \"Refresh\")."] = new[]
            {
                "Une opération précédente du launcher a été interrompue, le dossier du jeu n'est modifié qu'à moitié. Le launcher le remettra dans son état antérieur avant toute modification (ou tout de suite : « Actualiser »).",
                "Un'operazione precedente del launcher è stata interrotta, la cartella del gioco è modificata solo a metà. Il launcher la ripristina prima di qualsiasi modifica (o subito: \"Ricarica\").",
                "启动器之前的一次操作被中断，游戏文件夹只改了一半。启动器会在做任何修改之前先将其恢复（或立即恢复：“刷新”）。",
                "Una operación anterior del launcher se interrumpió y la carpeta del juego quedó cambiada a medias. El launcher la dejará como estaba antes de cambiar nada (o ahora mismo: «Actualizar lista»).",
                "Uma operação anterior do launcher foi interrompida e a pasta do jogo ficou alterada pela metade. O launcher a restaurará ao estado anterior antes de alterar qualquer coisa (ou agora mesmo: \"Recarregar\").",
            },
            ["{0} file(s) of the mod are missing or changed (e.g. {1}). \"Reinstall\" repairs that."] = new[]
            {
                "{0} fichier(s) du mod manquent ou ont été modifiés (p. ex. {1}). « Réinstaller » corrige cela.",
                "{0} file della mod mancano o sono stati modificati (ad es. {1}). \"Reinstalla\" li ripara.",
                "模组有 {0} 个文件缺失或被修改（例如 {1}）。“重新安装”可以修复。",
                "Faltan o han cambiado {0} archivo(s) del mod (p. ej. {1}). «Reinstalar» lo arregla.",
                "Há {0} arquivo(s) do mod faltando ou alterado(s) (por ex. {1}). \"Reinstalar\" corrige isso.",
            },
            ["{0} picture(s)"] = new[]
            {
                "{0} image(s)",
                "{0} immagine/i",
                "{0} 张图片",
                "{0} imagen(es)",
                "{0} imagem(ns)",
            },
            ["  ·  default folder in the game folder"] = new[]
            {
                "  ·  dossier par défaut dans le dossier du jeu",
                "  ·  cartella predefinita nella cartella del gioco",
                "  ·  游戏文件夹中的默认文件夹",
                "  ·  carpeta predeterminada en la carpeta del juego",
                "  ·  pasta padrão na pasta do jogo",
            },
            ["latest"] = new[]
            {
                "la plus récente",
                "più recente",
                "最新",
                "más reciente",
                "mais recente",
            },
            ["test"] = new[]
            {
                "test",
                "prova",
                "测试",
                "prueba",
                "teste",
            },
            ["installed"] = new[]
            {
                "installée",
                "installata",
                "已安装",
                "instalada",
                "instalada",
            },
            ["Launcher {0} is out (you have {1}). It restarts afterwards."] = new[]
            {
                "Le launcher {0} est disponible (vous avez la {1}). Il redémarre ensuite.",
                "È uscito il launcher {0} (hai la {1}). Poi si riavvia.",
                "启动器 {0} 已发布（你的是 {1}）。更新后会重新启动。",
                "Ya está disponible el launcher {0} (tienes la {1}). Después se reinicia.",
                "O launcher {0} já está disponível (você tem a {1}). Ele reinicia depois.",
            },
            ["ShipbreakerVR {0} is out (installed: {1})."] = new[]
            {
                "ShipbreakerVR {0} est disponible (installée : {1}).",
                "È uscita ShipbreakerVR {0} (installata: {1}).",
                "ShipbreakerVR {0} 已发布（已安装：{1}）。",
                "Ya está disponible ShipbreakerVR {0} (instalada: {1}).",
                "O ShipbreakerVR {0} já está disponível (instalada: {1}).",
            },
            ["Update to {0}"] = new[]
            {
                "Mettre à jour vers {0}",
                "Aggiorna a {0}",
                "更新到 {0}",
                "Actualizar a {0}",
                "Atualizar para {0}",
            },
            ["Reinstall"] = new[]
            {
                "Réinstaller",
                "Reinstalla",
                "重新安装",
                "Reinstalar",
                "Reinstalar",
            },
            ["Go back to {0}"] = new[]
            {
                "Revenir à {0}",
                "Torna a {0}",
                "回退到 {0}",
                "Volver a {0}",
                "Voltar para {0}",
            },
            ["Delete desktop shortcut"] = new[]
            {
                "Supprimer le raccourci",
                "Elimina collegamento",
                "删除桌面快捷方式",
                "Borrar acceso directo",
                "Excluir atalho",
            },
            ["Looking for versions on GitHub ({0}) …"] = new[]
            {
                "Recherche de versions sur GitHub ({0})…",
                "Cerco versioni su GitHub ({0})…",
                "正在 GitHub（{0}）上查找版本…",
                "Buscando versiones en GitHub ({0})…",
                "Procurando versões no GitHub ({0})…",
            },
            ["The launcher release {0} holds a program that calls itself {1}; it is not offered again."] = new[]
            {
                "La version {0} du launcher contient un programme qui se présente comme {1} ; elle ne sera plus proposée.",
                "La release {0} del launcher contiene un programma che si chiama {1}; non verrà più proposta.",
                "启动器版本 {0} 中的程序自称 {1}；不会再提供此版本。",
                "La versión {0} del launcher contiene un programa que se identifica como {1}; no se volverá a ofrecer.",
                "A versão {0} do launcher contém um programa que se identifica como {1}; ela não será oferecida de novo.",
            },
            ["New launcher version: {0}"] = new[]
            {
                "Nouvelle version du launcher : {0}",
                "Nuova versione del launcher: {0}",
                "新的启动器版本：{0}",
                "Nueva versión del launcher: {0}",
                "Nova versão do launcher: {0}",
            },
            ["GitHub not reachable: "] = new[]
            {
                "GitHub inaccessible : ",
                "GitHub non raggiungibile: ",
                "无法连接 GitHub：",
                "No se puede acceder a GitHub: ",
                "Não foi possível acessar o GitHub: ",
            },
            ["There is a developer build of the mod in BepInEx\\scripts. Both together load the mod twice. Install anyway?"] = new[]
            {
                "Il y a une version de développement du mod dans BepInEx\\scripts. Les deux ensemble chargent le mod deux fois. Installer quand même ?",
                "In BepInEx\\scripts c'è una versione di sviluppo della mod. Insieme caricano la mod due volte. Installare comunque?",
                "BepInEx\\scripts 中有模组的开发版本。两者同时存在会使模组加载两次。仍要安装吗？",
                "Hay una versión de desarrollo del mod en BepInEx\\scripts. Juntas cargan el mod dos veces. ¿Instalar de todos modos?",
                "Há uma versão de desenvolvimento do mod em BepInEx\\scripts. As duas juntas carregam o mod duas vezes. Instalar mesmo assim?",
            },
            ["Disclaimer agreed to."] = new[]
            {
                "Clause de non-responsabilité acceptée.",
                "Esclusione di responsabilità accettata.",
                "已同意免责声明。",
                "Exención de responsabilidad aceptada.",
                "Isenção de responsabilidade aceita.",
            },
            ["Download already there."] = new[]
            {
                "Téléchargement déjà présent.",
                "Download già presente.",
                "已下载过。",
                "El archivo ya está descargado.",
                "O arquivo já foi baixado.",
            },
            ["Downloading {0} …"] = new[]
            {
                "Téléchargement de {0}…",
                "Scarico {0}…",
                "正在下载 {0}…",
                "Descargando {0}…",
                "Baixando {0}…",
            },
            ["Choose release ZIP"] = new[]
            {
                "Choisir le ZIP d'une version",
                "Scegli lo ZIP di una release",
                "选择版本 ZIP",
                "Elegir el ZIP de una versión",
                "Escolher o ZIP de uma versão",
            },
            ["Downloading launcher {0} …"] = new[]
            {
                "Téléchargement du launcher {0}…",
                "Scarico il launcher {0}…",
                "正在下载启动器 {0}…",
                "Descargando el launcher {0}…",
                "Baixando o launcher {0}…",
            },
            ["Choose a folder for your own posters (or create one)"] = new[]
            {
                "Choisissez un dossier pour vos affiches (ou créez-en un)",
                "Scegli una cartella per i tuoi poster (o creane una)",
                "选择用于自定义海报的文件夹（或新建一个）",
                "Elige una carpeta para tus pósteres (o crea una)",
                "Escolha uma pasta para seus pôsteres (ou crie uma)",
            },
            ["Poster folder: {0}"] = new[]
            {
                "Dossier d'affiches : {0}",
                "Cartella poster: {0}",
                "海报文件夹：{0}",
                "Carpeta de pósteres: {0}",
                "Pasta de pôsteres: {0}",
            },
            ["Use the default folder in the game folder again?\nThe pictures stay in\n{0}"] = new[]
            {
                "Utiliser à nouveau le dossier par défaut dans le dossier du jeu ?\nLes images restent dans\n{0}",
                "Usare di nuovo la cartella predefinita nella cartella del gioco?\nLe immagini restano in\n{0}",
                "重新使用游戏文件夹中的默认文件夹吗？\n图片仍保留在\n{0}",
                "¿Volver a usar la carpeta predeterminada en la carpeta del juego?\nLas imágenes se quedan en\n{0}",
                "Usar de novo a pasta padrão na pasta do jogo?\nAs imagens continuam em\n{0}",
            },
            ["Desktop shortcut deleted."] = new[]
            {
                "Raccourci sur le bureau supprimé.",
                "Collegamento sul desktop eliminato.",
                "已删除桌面快捷方式。",
                "Acceso directo del escritorio borrado.",
                "Atalho da área de trabalho excluído.",
            },
            ["Desktop shortcut created: {0}"] = new[]
            {
                "Raccourci sur le bureau créé : {0}",
                "Collegamento sul desktop creato: {0}",
                "已创建桌面快捷方式：{0}",
                "Acceso directo en el escritorio creado: {0}",
                "Atalho da área de trabalho criado: {0}",
            },
            ["No write access to the game folder. Please start the launcher with right-click → \"Run as administrator\"."] = new[]
            {
                "Pas d'accès en écriture au dossier du jeu. Veuillez lancer le launcher par clic droit → « Exécuter en tant qu'administrateur ».",
                "Nessun accesso in scrittura alla cartella del gioco. Avvia il launcher con clic destro → \"Esegui come amministratore\".",
                "没有游戏文件夹的写入权限。请右键单击启动器 →“以管理员身份运行”。",
                "Sin permiso de escritura en la carpeta del juego. Inicia el launcher con clic derecho → «Ejecutar como administrador».",
                "Sem permissão de gravação na pasta do jogo. Clique com o botão direito no launcher → \"Executar como administrador\".",
            },
            ["Error: "] = new[]
            {
                "Erreur : ",
                "Errore: ",
                "错误：",
                "Error: ",
                "Erro: ",
            },
            ["Uninstall ShipbreakerVR"] = new[]
            {
                "Désinstaller ShipbreakerVR",
                "Disinstalla ShipbreakerVR",
                "卸载 ShipbreakerVR",
                "Desinstalar ShipbreakerVR",
                "Desinstalar o ShipbreakerVR",
            },
            ["The mod is removed from the game folder; the game then starts without VR again.\nOwn posters and save games are kept."] = new[]
            {
                "Le mod est retiré du dossier du jeu ; le jeu se lance ensuite de nouveau sans VR.\nVos affiches et vos sauvegardes sont conservées.",
                "La mod viene rimossa dalla cartella del gioco; il gioco si avvierà di nuovo senza VR.\nI tuoi poster e i salvataggi vengono conservati.",
                "模组将从游戏文件夹中移除，之后游戏将不再以 VR 方式启动。\n自定义海报和存档会保留。",
                "El mod se quita de la carpeta del juego; después el juego vuelve a iniciarse sin VR.\nTus pósteres y partidas guardadas se conservan.",
                "O mod é removido da pasta do jogo; depois o jogo volta a iniciar sem VR.\nSeus pôsteres e jogos salvos são mantidos.",
            },
            ["Also delete the mod's settings"] = new[]
            {
                "Supprimer aussi les paramètres du mod",
                "Elimina anche le impostazioni della mod",
                "同时删除模组的设置",
                "Borrar también los ajustes del mod",
                "Excluir também as configurações do mod",
            },
            ["Uninstall"] = new[]
            {
                "Désinstaller",
                "Disinstalla",
                "卸载",
                "Desinstalar",
                "Desinstalar",
            },
            ["Hardspace: Shipbreaker is still running. Please quit the game first."] = new[]
            {
                "Hardspace: Shipbreaker est encore en cours d'exécution. Veuillez d'abord quitter le jeu.",
                "Hardspace: Shipbreaker è ancora in esecuzione. Chiudi prima il gioco.",
                "Hardspace: Shipbreaker 仍在运行。请先退出游戏。",
                "Hardspace: Shipbreaker sigue en marcha. Cierra antes el juego.",
                "O Hardspace: Shipbreaker ainda está em execução. Feche o jogo primeiro.",
            },
            ["The ZIP file contains an invalid path: {0}"] = new[]
            {
                "Le fichier ZIP contient un chemin non valide : {0}",
                "Il file ZIP contiene un percorso non valido: {0}",
                "ZIP 文件中包含无效路径：{0}",
                "El archivo ZIP contiene una ruta no válida: {0}",
                "O arquivo ZIP contém um caminho inválido: {0}",
            },
            ["The ZIP file contains a file that does not belong to a ShipbreakerVR release: {0}\nIt is not installed. If it is a newer release, please update the launcher first."] = new[]
            {
                "Le fichier ZIP contient un fichier qui n'appartient pas à une version de ShipbreakerVR : {0}\nIl n'est pas installé. S'il s'agit d'une version plus récente, veuillez d'abord mettre à jour le launcher.",
                "Il file ZIP contiene un file che non appartiene a una release di ShipbreakerVR: {0}\nNon viene installato. Se è una release più recente, aggiorna prima il launcher.",
                "ZIP 文件中包含不属于 ShipbreakerVR 版本的文件：{0}\n不会安装。如果这是更新的版本，请先更新启动器。",
                "El archivo ZIP contiene un archivo que no pertenece a una versión de ShipbreakerVR: {0}\nNo se instala. Si es una versión más reciente, actualiza antes el launcher.",
                "O arquivo ZIP contém um arquivo que não pertence a uma versão do ShipbreakerVR: {0}\nEle não será instalado. Se for uma versão mais nova, atualize o launcher primeiro.",
            },
            ["This is not a ShipbreakerVR release ZIP (ShipbreakerVR.dll is missing)."] = new[]
            {
                "Ce n'est pas un ZIP de version de ShipbreakerVR (ShipbreakerVR.dll est absent).",
                "Questo non è lo ZIP di una release di ShipbreakerVR (manca ShipbreakerVR.dll).",
                "这不是 ShipbreakerVR 版本的 ZIP（缺少 ShipbreakerVR.dll）。",
                "Este no es el ZIP de una versión de ShipbreakerVR (falta ShipbreakerVR.dll).",
                "Este não é o ZIP de uma versão do ShipbreakerVR (falta o ShipbreakerVR.dll).",
            },
            ["{0} entries of the installation record name no place of the mod and are passed over."] = new[]
            {
                "{0} entrées du journal d'installation ne désignent aucun emplacement du mod et sont ignorées.",
                "{0} voci del registro di installazione non indicano posizioni della mod e vengono saltate.",
                "安装记录中有 {0} 个条目指向的不是模组的位置，已跳过。",
                "{0} entradas del registro de instalación no indican ningún lugar del mod y se omiten.",
                "{0} entradas do registro de instalação não apontam para nenhum local do mod e foram ignoradas.",
            },
            ["Removing the old version …"] = new[]
            {
                "Suppression de l'ancienne version…",
                "Rimuovo la versione precedente…",
                "正在移除旧版本…",
                "Quitando la versión anterior…",
                "Removendo a versão anterior…",
            },
            ["Installing {0} files …"] = new[]
            {
                "Installation de {0} fichiers…",
                "Installo {0} file…",
                "正在安装 {0} 个文件…",
                "Instalando {0} archivos…",
                "Instalando {0} arquivos…",
            },
            ["BepInEx was there already or is used by other mods: {0} of its files stay as they are."] = new[]
            {
                "BepInEx était déjà là ou est utilisé par d'autres mods : {0} de ses fichiers restent tels quels.",
                "BepInEx era già presente o è usato da altre mod: {0} dei suoi file restano come sono.",
                "BepInEx 之前已存在或被其他模组使用：其中 {0} 个文件保持不变。",
                "BepInEx ya estaba o lo usan otros mods: {0} de sus archivos se quedan como están.",
                "O BepInEx já estava instalado ou é usado por outros mods: {0} dos arquivos dele ficam como estão.",
            },
            ["{0} document(s) or picture(s) of the same name were in the game folder already and are not the mod's: they stay as they are."] = new[]
            {
                "{0} document(s) ou image(s) du même nom se trouvaient déjà dans le dossier du jeu et n'appartiennent pas au mod : ils restent tels quels.",
                "Nella cartella del gioco c'erano già {0} documenti o immagini con lo stesso nome che non sono della mod: restano come sono.",
                "游戏文件夹中已有 {0} 个同名文档或图片，它们不属于模组，将保持不变。",
                "En la carpeta del juego ya había {0} documento(s) o imagen(es) con el mismo nombre que no son del mod: se quedan como están.",
                "Já havia na pasta do jogo {0} documento(s) ou imagem(ns) com o mesmo nome que não são do mod: eles ficam como estão.",
            },
            ["launcher {0}"] = new[]
            {
                "launcher {0}",
                "launcher {0}",
                "启动器 {0}",
                "launcher {0}",
                "launcher {0}",
            },
            ["installed {0} ({1})"] = new[]
            {
                "{0} installée ({1})",
                "installata {0} ({1})",
                "已安装 {0}（{1}）",
                "instalada {0} ({1})",
                "instalada {0} ({1})",
            },
            ["{0} → {1} ({2})"] = new[]
            {
                "{0} → {1} ({2})",
                "{0} → {1} ({2})",
                "{0} → {1}（{2}）",
                "{0} → {1} ({2})",
                "{0} → {1} ({2})",
            },
            ["ShipbreakerVR {0} is installed. Record: {1}"] = new[]
            {
                "ShipbreakerVR {0} est installé. Journal : {1}",
                "ShipbreakerVR {0} è installata. Registro: {1}",
                "ShipbreakerVR {0} 已安装。记录：{1}",
                "ShipbreakerVR {0} está instalado. Registro: {1}",
                "O ShipbreakerVR {0} está instalado. Registro: {1}",
            },
            ["Error – restoring the previous state …"] = new[]
            {
                "Erreur – restauration de l'état précédent…",
                "Errore – ripristino lo stato precedente…",
                "出错——正在恢复之前的状态…",
                "Error: restaurando el estado anterior…",
                "Erro – restaurando o estado anterior…",
            },
            ["ShipbreakerVR has been removed."] = new[]
            {
                "ShipbreakerVR a été supprimé.",
                "ShipbreakerVR è stata rimossa.",
                "ShipbreakerVR 已移除。",
                "ShipbreakerVR se ha quitado.",
                "O ShipbreakerVR foi removido.",
            },
            ["An earlier run was interrupted – putting the game folder back as it was before it first …"] = new[]
            {
                "Une opération précédente a été interrompue – remise préalable du dossier du jeu dans son état antérieur…",
                "Un'operazione precedente è stata interrotta – prima ripristino la cartella del gioco com'era…",
                "之前的一次操作被中断——先将游戏文件夹恢复到之前的状态…",
                "Una operación anterior se interrumpió: primero se deja la carpeta del juego como estaba…",
                "Uma operação anterior foi interrompida – primeiro a pasta do jogo volta a ficar como estava…",
            },
            ["Another launcher window is changing this game folder right now. Please wait until it has finished."] = new[]
            {
                "Une autre fenêtre du launcher modifie ce dossier de jeu en ce moment. Veuillez attendre qu'elle ait terminé.",
                "Un'altra finestra del launcher sta modificando questa cartella del gioco. Attendi che finisca.",
                "另一个启动器窗口正在修改此游戏文件夹。请等待其完成。",
                "Otra ventana del launcher está modificando esta carpeta del juego. Espera a que termine.",
                "Outra janela do launcher está alterando esta pasta do jogo agora. Aguarde até terminar.",
            },
            ["BepInEx stays installed (other BepInEx mods, or it was there before the mod)."] = new[]
            {
                "BepInEx reste installé (autres mods BepInEx, ou il était là avant le mod).",
                "BepInEx resta installato (altre mod BepInEx, oppure c'era già prima della mod).",
                "BepInEx 保留安装（有其他 BepInEx 模组，或在安装本模组前就已存在）。",
                "BepInEx sigue instalado (hay otros mods de BepInEx, o ya estaba antes del mod).",
                "O BepInEx continua instalado (há outros mods de BepInEx, ou ele já existia antes do mod).",
            },
            ["The mod's settings are removed too."] = new[]
            {
                "Les paramètres du mod sont aussi supprimés.",
                "Vengono rimosse anche le impostazioni della mod.",
                "模组的设置也会被删除。",
                "También se borran los ajustes del mod.",
                "As configurações do mod também são removidas.",
            },
            ["Please choose a folder on a drive of this PC, not a whole drive and not a network folder."] = new[]
            {
                "Veuillez choisir un dossier sur un lecteur de ce PC, et non un lecteur entier ou un dossier réseau.",
                "Scegli una cartella su un'unità di questo PC, non un'intera unità né una cartella di rete.",
                "请选择本电脑驱动器上的文件夹，不要选择整个驱动器或网络文件夹。",
                "Elige una carpeta en una unidad de este PC, no una unidad entera ni una carpeta de red.",
                "Escolha uma pasta em uma unidade deste PC, e não uma unidade inteira ou uma pasta de rede.",
            },
            ["Please choose a folder outside the game folder."] = new[]
            {
                "Veuillez choisir un dossier en dehors du dossier du jeu.",
                "Scegli una cartella fuori dalla cartella del gioco.",
                "请选择游戏文件夹之外的文件夹。",
                "Elige una carpeta fuera de la carpeta del juego.",
                "Escolha uma pasta fora da pasta do jogo.",
            },
            ["Network folders do not work, please choose a folder on a drive of this PC."] = new[]
            {
                "Les dossiers réseau ne fonctionnent pas, veuillez choisir un dossier sur un lecteur de ce PC.",
                "Le cartelle di rete non funzionano, scegli una cartella su un'unità di questo PC.",
                "网络文件夹无法使用，请选择本电脑驱动器上的文件夹。",
                "Las carpetas de red no funcionan; elige una carpeta en una unidad de este PC.",
                "Pastas de rede não funcionam; escolha uma pasta em uma unidade deste PC.",
            },
            ["The old poster folder still holds files that already exist in the new folder ({0}). Please tidy up\n{1}\nand try again."] = new[]
            {
                "L'ancien dossier d'affiches contient encore des fichiers qui existent déjà dans le nouveau dossier ({0}). Veuillez faire le tri dans\n{1}\npuis réessayer.",
                "La vecchia cartella dei poster contiene ancora file che esistono già nella nuova cartella ({0}). Fai ordine in\n{1}\ne riprova.",
                "旧海报文件夹中仍有新文件夹里已存在的文件（{0}）。请整理\n{1}\n后重试。",
                "La carpeta de pósteres anterior aún contiene archivos que ya existen en la nueva ({0}). Ordena\n{1}\ny vuelve a intentarlo.",
                "A pasta de pôsteres anterior ainda contém arquivos que já existem na nova pasta ({0}). Organize\n{1}\ne tente novamente.",
            },
            ["Moved {0} file(s) to the new folder."] = new[]
            {
                "{0} fichier(s) déplacé(s) vers le nouveau dossier.",
                "Spostati {0} file nella nuova cartella.",
                "已将 {0} 个文件移到新文件夹。",
                "Se han movido {0} archivo(s) a la nueva carpeta.",
                "{0} arquivo(s) movido(s) para a nova pasta.",
            },
            ["Could not link the poster folder: {0} exists already."] = new[]
            {
                "Impossible de lier le dossier d'affiches : {0} existe déjà.",
                "Impossibile collegare la cartella dei poster: {0} esiste già.",
                "无法链接海报文件夹：{0} 已存在。",
                "No se ha podido enlazar la carpeta de pósteres: {0} ya existe.",
                "Não foi possível vincular a pasta de pôsteres: {0} já existe.",
            },
            ["Please choose a folder on a drive of this PC, not a whole drive."] = new[]
            {
                "Veuillez choisir un dossier sur un lecteur de ce PC, pas un lecteur entier.",
                "Scegli una cartella su un'unità di questo PC, non un'intera unità.",
                "请选择本电脑驱动器上的文件夹，不要选择整个驱动器。",
                "Elige una carpeta en una unidad de este PC, no una unidad entera.",
                "Escolha uma pasta em uma unidade deste PC, e não uma unidade inteira.",
            },
            ["Could not link the poster folder: {0}"] = new[]
            {
                "Impossible de lier le dossier d'affiches : {0}",
                "Impossibile collegare la cartella dei poster: {0}",
                "无法链接海报文件夹：{0}",
                "No se ha podido enlazar la carpeta de pósteres: {0}",
                "Não foi possível vincular a pasta de pôsteres: {0}",
            },
            ["The launcher cannot write to its own folder. Please download the new version by hand or move the launcher to another folder (e.g. Documents)."] = new[]
            {
                "Le launcher ne peut pas écrire dans son propre dossier. Veuillez télécharger la nouvelle version à la main ou déplacer le launcher dans un autre dossier (p. ex. Documents).",
                "Il launcher non può scrivere nella propria cartella. Scarica a mano la nuova versione o sposta il launcher in un'altra cartella (ad es. Documenti).",
                "启动器无法写入自己的文件夹。请手动下载新版本，或将启动器移到其他文件夹（例如“文档”）。",
                "El launcher no puede escribir en su propia carpeta. Descarga la nueva versión a mano o mueve el launcher a otra carpeta (p. ej. Documentos).",
                "O launcher não consegue gravar na própria pasta. Baixe a nova versão manualmente ou mova o launcher para outra pasta (por ex. Documentos).",
            },
            ["The downloaded file is not a program."] = new[]
            {
                "Le fichier téléchargé n'est pas un programme.",
                "Il file scaricato non è un programma.",
                "下载的文件不是程序。",
                "El archivo descargado no es un programa.",
                "O arquivo baixado não é um programa.",
            },
            ["What's new?"] = new[]
            {
                "Quoi de neuf ?",
                "Novità",
                "更新内容",
                "Novedades",
                "Novidades",
            },
            ["Español, Français, Italiano, Português and 简体中文 are machine-translated.\nFound a mistake? Feedback is welcome."] = new[]
            {
                "Español, Français, Italiano, Português et 简体中文 sont traduits automatiquement.\nVous avez trouvé une erreur ? Vos retours sont les bienvenus.",
                "Español, Français, Italiano, Português e 简体中文 sono tradotti automaticamente.\nHai trovato un errore? Ogni segnalazione è benvenuta.",
                "Español、Français、Italiano、Português 和简体中文均为机器翻译。\n发现错误？欢迎反馈。",
                "Español, Français, Italiano, Português y 简体中文 están traducidos automáticamente.\n¿Has encontrado un error? Agradecemos cualquier comentario.",
                "Español, Français, Italiano, Português e 简体中文 foram traduzidos automaticamente.\nEncontrou um erro? Seu feedback é bem-vindo.",
            },
        };
    }
}
