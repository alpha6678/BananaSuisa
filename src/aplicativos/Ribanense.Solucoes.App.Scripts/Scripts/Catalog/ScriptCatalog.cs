using System.IO;
using Ribanense.Solucoes.App.Scripts.Scripts.Commands;

namespace Ribanense.Solucoes.App.Scripts.Scripts.Catalog;

/// <summary>
/// Catálogo de correções para Windows 10 e 11. Cada script reúne ações
/// de diagnóstico e reparo com os comandos oficiais da Microsoft.
/// </summary>
public static class ScriptCatalog
{
    public const string CategorySistema = "Sistema";
    public const string CategoryWindowsUpdate = "Windows Update";
    public const string CategoryRede = "Rede";
    public const string CategoryDisco = "Disco e limpeza";
    public const string CategoryInterface = "Interface e pesquisa";
    public const string CategoryLoja = "Loja e aplicativos";
    public const string CategoryDispositivos = "Impressão e dispositivos";
    public const string CategoryCheckout = "Checkout";
    public const string CategoryRemoto = "Área remota";
    public const string CategoryEnergia = "Energia";

    public static IReadOnlyList<CatalogScript> All { get; } = Build();

    private static IReadOnlyList<CatalogScript> Build()
    {
        return new CatalogScript[]
        {
            PrepareComputer(),
            RepairSystemFiles(),
            WmiRepository(),
            WindowsUpdate(),
            NetworkRepair(),
            DiskCleanup(),
            WindowsInterface(),
            StoreAndApps(),
            Devices(),
            CleanComPorts(),
            RepairRdpFileTransfer(),
            EnergyReports(),
        };
    }

    private static CatalogScript PrepareComputer() => new(
        id: "com.ribanense.scripts.prepare",
        name: "Preparar o computador",
        description: "Mostra o estado da máquina e cria um ponto de restauração antes de qualquer reparo.",
        category: CategorySistema,
        details: "Quando usar: no começo do atendimento, antes de DISM, Windows Update ou reset de rede.\n\nO relatório só lê: versão do Windows, usuário, WinGet, discos e memória. O ponto de restauração permite voltar atrás se um reparo piorar o sistema. O Windows aceita no máximo um ponto a cada 24 horas.\n\nNão altera programas, arquivos pessoais nem configurações.",
        requiresElevation: true,
        actions: new[]
        {
            Action("report", "Gerar relatório", "Coleta Windows, build, usuário, PowerShell, WinGet, discos e memória. Somente leitura.",
                () => Steps(Ps("Relatório do ambiente", EnvironmentReportScript, elevate: false))),
            Action("restore-point", "Criar ponto de restauração", "Cria o ponto Ribanense Soluções para desfazer um reparo se precisar.",
                () => Steps(Ps("Criar ponto de restauração", RestorePointScript, elevate: true)),
                requiresElevation: true),
        });

    private static CatalogScript RepairSystemFiles() => new(
        id: "com.ribanense.scripts.repair-system-files",
        name: "Reparar arquivos do sistema",
        description: "Corrige arquivos protegidos do Windows quando o sistema falha, trava ou atualiza pela metade.",
        category: CategorySistema,
        details: "Quando usar: tela azul, DLL faltando, Windows Update que instala e desfaz, ou programas do sistema que não abrem.\n\nO DISM repara a imagem do Windows. Em seguida o SFC usa essa imagem para restaurar arquivos protegidos. A ordem importa: SFC sozinho falha se a imagem estiver corrompida. Pode levar vários minutos e precisa de internet se o DISM baixar componentes.\n\nNão formata o PC, não apaga documentos e não desinstala programas. Ao final, o log mostra o resumo do CBS.log.",
        requiresElevation: true,
        actions: new[]
        {
            Action("repair", "Reparar agora", "DISM RestoreHealth, depois sfc /scannow, e o resumo do CBS.log.",
                () => Steps(Ps("Reparar arquivos do sistema", RepairSystemFilesScript, elevate: true)),
                requiresElevation: true),
        });


    private static CatalogScript WmiRepository() => new(
        id: "com.ribanense.scripts.wmi",
        name: "Repositório WMI",
        description: "Recupera o inventário interno do Windows quando programas, atualização ou o próprio app não leem hardware e serviços.",
        category: CategorySistema,
        details: "Quando usar: erro de WMI, inventário vazio, scripts que não leem disco/serviço, ou Windows Update que falha depois de corrupção.\n\nComece por Verificar. Se estiver inconsistente, Recuperar tenta salvar o que ainda dá para ler. Redefinir é último recurso: volta o repositório ao estado de fábrica e pode quebrar programas que dependem dele.\n\nNão mexe em arquivos pessoais.",
        requiresElevation: true,
        actions: new[]
        {
            Action("verify", "Verificar", "Só confere se o repositório WMI está consistente. Não altera nada.",
                () => Steps(Cmd("Verificar repositório WMI", "winmgmt.exe", new[] { "/verifyrepository" }, elevate: true)),
                requiresElevation: true),
            Action("salvage", "Recuperar", "Reconstrói o repositório preservando o que ainda puder ser lido.",
                () => Steps(Cmd("Recuperar repositório WMI", "winmgmt.exe", new[] { "/salvagerepository" }, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A recuperação reconstrói o repositório WMI preservando o que ainda puder ser lido. Continuar?",
                requiresElevation: true),
            Action("reset", "Redefinir", "Último recurso: volta o WMI ao estado inicial.",
                () => Steps(Cmd("Redefinir repositório WMI", "winmgmt.exe", new[] { "/resetrepository" }, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Redefinir o WMI volta o repositório ao estado inicial e pode afetar programas que dependem dele. Continuar?",
                isDestructive: true,
                requiresElevation: true),
        });

    private static CatalogScript WindowsUpdate() => new(
        id: "com.ribanense.scripts.reset-windows-update",
        name: "Windows Update",
        description: "Destrava a atualização do Windows quando ela baixa, falha ou volta com acesso negado.",
        category: CategoryWindowsUpdate,
        details: "Quando usar: atualização presa em 0% ou 100%, erro ao procurar updates, ou 0x80070005 (acesso negado).\n\nResetar para os serviços, guarda SoftwareDistribution e catroot2 com data/hora e religa o Update. Se o reset falhar por permissão, Reparar permissões devolve WinSxS e SoftwareDistribution ao padrão.\n\nNão apaga políticas de grupo, WSUS nem atualizações já instaladas. Reinicie depois.",
        requiresElevation: true,
        requiresRestart: true,
        actions: new[]
        {
            Action("reset", "Resetar agora", "Para os serviços, recria o cache e religa o Windows Update.",
                () => Steps(Ps("Resetar Windows Update", ResetWindowsUpdateScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Os serviços de atualização serão interrompidos e o cache será recriado. Continuar?",
                requiresRestart: true,
                requiresElevation: true),
            Action("permissions", "Reparar permissões", "Use se o reset falhar com acesso negado. Restaura WinSxS e SoftwareDistribution.",
                () => Steps(Ps("Reparar permissões", UpdatePermissionsScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "As permissões das pastas de atualização serão restauradas ao padrão. Continuar?",
                requiresRestart: true,
                requiresElevation: true),
        });

    private static CatalogScript NetworkRepair() => new(
        id: "com.ribanense.scripts.network",
        name: "Reparar a rede",
        description: "Resolve site que não abre, IP errado, DNS velho, relógio fora de hora e pilha de rede corrompida.",
        category: CategoryRede,
        details: "Quando usar: internet caiu, só alguns sites falham, o PC pegou IP inválido, ou HTTPS/Store/Update reclamam de certificado por causa da hora.\n\nComece pelo mais leve: limpar DNS, renovar IP, sincronizar a hora. Resetar a pilha é o último passo: redefine Winsock e TCP/IP, grava ipconfig /all no log e pede reinício.\n\nO teste do melhor DNS fica no item ao lado, na mesma categoria Rede.",
        requiresElevation: true,
        actions: new[]
        {
            Action("flush", "Limpar cache DNS", "Quando um site mudou de endereço e o Windows ainda guarda o antigo.",
                () => Steps(Cmd("Limpar cache DNS", "ipconfig.exe", new[] { "/flushdns" }, elevate: false))),
            Action("renew", "Renovar IP", "Pede outro endereço ao DHCP. A conexão cai por alguns segundos.",
                () => Steps(
                    Cmd("Liberar IP", "ipconfig.exe", new[] { "/release" }, elevate: false),
                    Cmd("Renovar IP", "ipconfig.exe", new[] { "/renew" }, elevate: false)),
                requiresConfirmation: true,
                confirmationMessage: "A conexão de rede cai por alguns segundos. Continuar?"),
            Action("sync", "Sincronizar hora", "Relógio errado quebra HTTPS, Microsoft Store e Windows Update.",
                () => Steps(Ps("Sincronizar hora", SyncTimeScript, elevate: true)),
                requiresElevation: true),
            Action("reset", "Resetar pilha de rede", "Último recurso: Winsock, TCP/IP, renovar IP e limpar DNS. Reinício obrigatório.",
                () => Steps(Ps("Resetar pilha de rede", ResetNetworkScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A pilha de rede será redefinida e o computador precisa reiniciar. Continuar?",
                requiresRestart: true,
                isDestructive: true,
                requiresElevation: true),
        });

    private static CatalogScript DiskCleanup() => new(
        id: "com.ribanense.scripts.disk-health",
        name: "Disco e limpeza",
        description: "Libera espaço e verifica o disco quando o Windows fica lento, o C: enche ou há erro de leitura.",
        category: CategoryDisco,
        details: "Quando usar: disco cheio, pasta TEMP enorme, Windows.old ocupando espaço, ou suspeita de setor/arquivo corrompido no disco do sistema.\n\nLimpar temporários apaga só o TEMP do usuário. A Limpeza de Disco abre a ferramenta do Windows para o restante. Verificar disco com /scan não reinicia. O reparo com /f no disco do Windows só roda no próximo boot. Limpar WinSxS remove componentes antigos sem impedir desinstalar updates.\n\nNão apaga documentos nem formata o disco.",
        requiresElevation: true,
        actions: new[]
        {
            Action("clean-temp", "Limpar temporários", "Apaga o TEMP do usuário. Arquivos em uso são ignorados.",
                () => Steps(Ps("Limpar temporários", CleanTempScript, elevate: false)),
                requiresConfirmation: true,
                confirmationMessage: "Os arquivos temporários do usuário serão apagados. Continuar?"),
            Action("open-cleanmgr", "Abrir Limpeza de Disco", "Abre o cleanmgr no disco do sistema para escolher o que apagar.",
                () => Steps(new ShellCommandStep(
                    "Abrir Limpeza de Disco",
                    "cleanmgr.exe",
                    new[] { "/d", Environment.GetEnvironmentVariable("SystemDrive") ?? "C:" },
                    RequiresElevation: false,
                    ShowWindow: true))),
            Action("scan", "Verificar disco agora", "chkdsk /scan no disco do sistema, sem reiniciar.",
                () => Steps(Ps("Verificar disco (online)", DiskScanScript, elevate: true)),
                requiresElevation: true),
            Action("schedule", "Agendar reparo do disco", "Agenda chkdsk /f no próximo boot.",
                () => Steps(Ps("Agendar reparo do disco", DiskScheduleScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O reparo do disco do sistema só ocorre no próximo boot. Agendar agora?",
                requiresRestart: true,
                isDestructive: true,
                requiresElevation: true),
            Action("schedule-reboot", "Agendar e reiniciar", "Agenda o reparo e reinicia em 30 segundos. Use shutdown /a para cancelar.",
                () => Steps(Ps("Agendar reparo e reiniciar", DiskScheduleRebootScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O computador vai reiniciar em 30 segundos para reparar o disco. Continuar? Para cancelar o reinício: shutdown /a",
                requiresRestart: true,
                isDestructive: true,
                requiresElevation: true),
            Action("winsxs", "Limpar componentes antigos", "DISM StartComponentCleanup, sem ResetBase, para ainda desinstalar updates.",
                () => Steps(Ps("Limpar WinSxS", ComponentCleanupScript, elevate: true)),
                requiresElevation: true),
        });


    private static CatalogScript WindowsInterface() => new(
        id: "com.ribanense.scripts.start-menu",
        name: "Interface do Windows",
        description: "Recupera barra de tarefas, menu Iniciar, ícones, fontes e pesquisa quando a tela do Windows trava ou some.",
        category: CategoryInterface,
        details: "Quando usar: botão Iniciar não abre, barra some, ícones em branco, letras estranhas ou pesquisa que não acha nada.\n\nComece por Reiniciar o Explorer. Se o Iniciar continuar morto, use Reparar menu Iniciar. Ícones e miniaturas errados pedem reconstruir o cache. Fontes quebradas pedem limpar o cache de fontes. Pesquisa incompleta pede reconstruir o índice, o que pode levar horas.\n\nNão desinstala programas nem apaga arquivos pessoais. A barra some por alguns segundos enquanto o Explorer volta.",
        requiresElevation: true,
        actions: new[]
        {
            Action("restart-explorer", "Reiniciar o Explorer", "Primeiro passo quando a barra some ou a área de trabalho trava.",
                () => Steps(Ps("Reiniciar Explorer", RestartExplorerScript, elevate: false))),
            Action("repair", "Reparar menu Iniciar", "Encerra o host do Iniciar, limpa o cache de estado e registra de novo os pacotes.",
                () => Steps(Ps("Reparar menu Iniciar", StartMenuScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O menu Iniciar e o Explorer serão reiniciados. Continuar?",
                requiresElevation: true),
            Action("icons", "Reconstruir ícones", "Limpa iconcache/thumbcache e religa o Explorer quando o ícone aparece em branco.",
                () => Steps(Ps("Reconstruir cache de ícones", IconCacheScript, elevate: false)),
                requiresConfirmation: true,
                confirmationMessage: "O Explorer será reiniciado e o cache de ícones será apagado. Continuar?"),
            Action("fonts", "Limpar cache de fontes", "Recria o cache quando letras somem, trocam ou ficam ilegíveis.",
                () => Steps(Ps("Limpar cache de fontes", FontCacheScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O cache de fontes será apagado e o serviço reiniciado. Continuar?",
                requiresElevation: true),
            Action("search", "Reconstruir pesquisa", $"Apaga o índice para o Windows recriar. Neste sistema: {WindowsEnvironment.SearchIndexFileName} ({WindowsEnvironment.DisplayName}). Pode levar horas.",
                () => Steps(Ps("Reconstruir índice de pesquisa", SearchIndexScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A pesquisa do Windows fica incompleta até o índice ser refeito. Continuar?",
                requiresElevation: true),
        });

    private static CatalogScript StoreAndApps() => new(
        id: "com.ribanense.scripts.store",
        name: "Loja e WinGet",
        description: "Destrava a Microsoft Store e o comando winget quando o app não abre, não baixa ou não instala.",
        category: CategoryLoja,
        details: "Quando usar: Store em branco, download parado, ou winget que não é reconhecido.\n\nLimpar cache é o primeiro passo e não apaga aplicativos nem a conta. Se não bastar, registre a Store de novo. Para o WinGet, diagnostique e depois registre o App Installer. O reparo completo de pacotes continua no Gestor WinGet.",
        requiresElevation: true,
        actions: new[]
        {
            Action("reset-store", "Limpar cache da Store", "wsreset.exe. A Store abre sozinha ao terminar.",
                () => Steps(new ShellCommandStep(
                    "Limpar cache da Store",
                    "wsreset.exe",
                    Array.Empty<string>(),
                    RequiresElevation: false,
                    ShowWindow: true))),
            Action("register-store", "Registrar a Store de novo", "Use se limpar o cache não bastar.",
                () => Steps(Ps("Registrar Microsoft Store", ReregisterStoreScript, elevate: true)),
                requiresElevation: true),
            Action("diagnose-winget", "Diagnosticar WinGet", "Mostra se o App Installer e o comando winget estão presentes.",
                () => Steps(Ps("Diagnosticar WinGet", DiagnoseWingetScript, elevate: false))),
            Action("register-winget", "Registrar App Installer", "Reinstala o pacote que fornece o comando winget.",
                () => Steps(Ps("Registrar App Installer", ReregisterAppInstallerScript, elevate: true)),
                requiresElevation: true),
        });

    private static CatalogScript Devices() => new(
        id: "com.ribanense.scripts.devices",
        name: "Impressora, áudio, Bluetooth e USB",
        description: "Destrava fila de impressão, som, Bluetooth e aparelhos USB que somem sozinhos.",
        category: CategoryDispositivos,
        details: "Quando usar: impressora com trabalho preso, PC mudo, fone Bluetooth que não pareia, ou leitor/balança/impressora USB que desaparece.\n\nLimpar a fila apaga trabalhos pendentes. Reiniciar áudio é a correção leve; o reparo profundo continua no app Recuperação do Windows. Bluetooth religa o serviço de suporte. USB: diagnostique a suspensão seletiva e, se o aparelho some por economia de energia, desligue essa suspensão no plano ativo.",
        requiresElevation: true,
        actions: new[]
        {
            Action("print", "Limpar fila de impressão", "Para o spooler, apaga trabalhos presos e religa o serviço.",
                () => Steps(Ps("Limpar fila de impressão", PrintQueueScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Os trabalhos de impressão pendentes serão apagados. Continuar?",
                requiresElevation: true),
            Action("audio", "Reiniciar serviços de áudio", "Religa Windows Audio e o Audio Endpoint Builder quando o PC fica mudo.",
                () => Steps(Ps("Reiniciar serviços de áudio", AudioServicesScript, elevate: true)),
                requiresElevation: true),
            Action("bluetooth", "Reiniciar Bluetooth", "Religa o suporte Bluetooth quando o dispositivo cai ou não pareia.",
                () => Steps(Ps("Reiniciar Bluetooth", BluetoothScript, elevate: true)),
                requiresElevation: true),
            Action("usb-diagnose", "Diagnosticar USB", "Mostra se a suspensão seletiva USB está ligada no plano ativo.",
                () => Steps(Ps("Diagnosticar USB", UsbDiagnoseScript, elevate: false))),
            Action("usb-disable", "Desligar suspensão USB", "Impede o Windows de desligar portas USB para economizar energia.",
                () => Steps(Ps("Desligar suspensão USB", UsbDisableScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A suspensão seletiva USB será desligada no plano de energia atual. Continuar?",
                requiresElevation: true),
        });


    private static CatalogScript CleanComPorts() => new(
        id: "com.ribanense.scripts.com-ports",
        name: "Portas COM do checkout",
        description: "Encontra portas COM fantasmas que ocupam número e impedem a balança ou o pinpad de aparecer.",
        category: CategoryCheckout,
        details: "Quando usar: o Testador de Balanças não vê a COM, o número da porta mudou sozinho, ou há várias COMs mortas no Gerenciador de Dispositivos.\n\nListe primeiro. Remover fantasmas tira só o que não está conectado. Zerar o mapa COM é último recurso: renumera todas as portas e exige reinício. Faça isso só depois de ver a lista e anotar a COM da balança.",
        requiresElevation: true,
        actions: new[]
        {
            Action("list", "Listar portas", "Mostra portas COM presentes e fantasmas, sem alterar nada.",
                () => Steps(Ps("Listar portas COM", ComListScript, elevate: false))),
            Action("remove", "Remover fantasmas", "Remove dispositivos COM ocultos com pnputil.",
                () => Steps(Ps("Remover portas COM fantasmas", ComRemoveScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "As portas COM ocultas serão removidas. Continuar?",
                requiresElevation: true),
            Action("reset-comdb", "Zerar mapa COM", "Último recurso: zera o ComDB e renumera as portas. Reinício obrigatório.",
                () => Steps(Ps("Zerar COM Name Arbiter", ComResetDbScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Zerar o mapa COM renumera todas as portas seriais deste computador e exige reinício. Continuar?",
                requiresRestart: true,
                isDestructive: true,
                requiresElevation: true),
        });

    private static CatalogScript RepairRdpFileTransfer() => new(
        id: "com.ribanense.scripts.rdp-files",
        name: "Transferir arquivo pela área remota",
        description: "Corrige a cópia de arquivo na Área de Trabalho Remota quando só o ícone chega, sem erro e sem a janela de transferência.",
        category: CategoryRemoto,
        details: "Quando usar: Ctrl+C / Ctrl+V de um arquivo entre o PC local e a área remota; no destino aparece só o ícone, a janela de cópia do Windows não abre e não há mensagem de erro. Texto pode continuar colando.\n\nO RDP manda primeiro o nome e o ícone; o conteúdo vem depois, pelo rdpclip. Sem diálogo, o canal travou, as Unidades do cliente estão bloqueadas, ou o arquivo passa de 2 GB (a Microsoft documenta falha silenciosa acima disso).\n\nRode o diagnóstico no PC remoto. Reiniciar a área de transferência religa o rdpclip sem encerrar a sessão. Liberar cópia tira o bloqueio local de clipboard e unidades. No cliente, em mstsc > Recursos Locais, marque Área de Transferência e Unidades e reconecte. Arquivo grande: copie por \\\\tsclient\\c.",
        actions: new[]
        {
            Action("diagnose", "Diagnosticar", "Mostra sessão, rdpclip, políticas de clipboard/unidade e discos \\\\tsclient. Não altera nada.",
                () => Steps(Ps("Diagnosticar transferência RDP", RdpDiagnoseScript, elevate: false))),
            Action("restart-clip", "Reiniciar área de transferência", "Encerra e abre de novo o rdpclip.exe desta sessão, sem desconectar.",
                () => Steps(Ps("Reiniciar rdpclip", RdpRestartClipScript, elevate: false))),
            Action("allow-files", "Liberar cópia de arquivos", "Remove o bloqueio local de clipboard e de unidades. Reconecte depois.",
                () => Steps(Ps("Liberar arquivos no RDP", RdpAllowFilesScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Clipboard e unidades da Área de Trabalho Remota serão liberados neste computador. Uma política de domínio pode voltar a bloquear. Continuar?",
                requiresElevation: true),
        });

    private static CatalogScript EnergyReports() => new(
        id: "com.ribanense.scripts.energy",
        name: "Relatórios de energia",
        description: "Gera os relatórios oficiais de bateria, consumo e suspensão quando o notebook descarrega rápido ou não dorme direito.",
        category: CategoryEnergia,
        details: "Quando usar: bateria que acaba cedo, PC que esquenta parado, ou notebook que acorda sozinho.\n\nBateria mostra saúde e ciclos; em desktop sem bateria o HTML pode vir vazio. Energia observa o sistema por 60 segundos: deixe o computador ocioso. SleepStudy lista o que impediu a suspensão nos últimos dias, mais útil no Windows 11 com Modern Standby.\n\nSó gera HTML e abre no navegador. Não altera o plano de energia.",
        requiresElevation: true,
        actions: new[]
        {
            ReportAction("battery", "Relatório de bateria", "Saúde, ciclos e uso da bateria.", "battery-report.html", "/batteryreport"),
            ReportAction("energy", "Relatório de energia", "Observa 60 segundos e aponta o que gasta energia.", "energy-report.html", "/energy", "/duration", "60"),
            ReportAction("sleep", "Estudo de suspensão", "Mostra o que impediu o notebook de dormir nos últimos dias.", "sleepstudy-report.html", "/sleepstudy"),
        });

    private static ScriptAction ReportAction(
        string id,
        string label,
        string description,
        string fileName,
        string powercfgSwitch,
        params string[] extraArgs) =>
        Action(id, label, description,
            () =>
            {
                string output = Path.Combine(ReportsFolder(), fileName);
                var args = new List<string> { powercfgSwitch, "/output", output };
                args.AddRange(extraArgs);
                return Steps(
                    Cmd("Gerar " + label, "powercfg.exe", args, elevate: true),
                    Ps("Abrir relatório", $"Start-Process -FilePath '{EscapePs(output)}'", elevate: false));
            },
            requiresElevation: true);

    private static ScriptAction Action(
        string id,
        string label,
        string description,
        Func<IReadOnlyList<ShellCommandStep>> buildSteps,
        bool requiresConfirmation = false,
        string? confirmationMessage = null,
        bool requiresRestart = false,
        bool isDestructive = false,
        bool requiresElevation = false) =>
        new(id, label, description, buildSteps, requiresConfirmation, confirmationMessage, requiresRestart, isDestructive, requiresElevation);

    private static IReadOnlyList<ShellCommandStep> Steps(params ShellCommandStep[] steps) => steps;

    private static ShellCommandStep Ps(string description, string script, bool elevate) =>
        PowerShellCommand.Create(description, script, elevate);

    private static ShellCommandStep Cmd(string description, string exe, IReadOnlyList<string> args, bool elevate) =>
        new(description, exe, args, elevate);

    private static string ReportsFolder()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Ribanense Soluções",
            "apps",
            "com.ribanense.scripts",
            "relatorios");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string EscapePs(string value) => value.Replace("'", "''");

    private const string RestorePointScript = """
        $ErrorActionPreference = 'Stop'
        $drive = $env:SystemDrive + '\'
        Enable-ComputerRestore -Drive $drive
        Checkpoint-Computer -Description 'Ribanense Solucoes' -RestorePointType MODIFY_SETTINGS
        Write-Output 'Ponto de restauracao criado.'
        """;

    private const string EnvironmentReportScript = """
        $ErrorActionPreference = 'Continue'
        $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
        $build = [int]$cv.CurrentBuildNumber
        $family = if ($build -ge 22000) { 'Windows 11' } else { 'Windows 10' }
        Write-Output ("Sistema: {0} {1} (build {2})" -f $family, $cv.DisplayVersion, $cv.CurrentBuildNumber)
        Write-Output ("Produto: {0}" -f $cv.ProductName)
        Write-Output ("Computador: {0}" -f $env:COMPUTERNAME)
        Write-Output ("Usuario: {0}" -f $env:USERNAME)
        Write-Output ("PowerShell: {0}" -f $PSVersionTable.PSVersion)
        try {
            $wg = & winget.exe --version 2>$null
            Write-Output ("WinGet: {0}" -f ($wg | Out-String).Trim())
        } catch {
            Write-Output 'WinGet: nao disponivel'
        }
        Get-CimInstance Win32_OperatingSystem | ForEach-Object {
            $total = [math]::Round($_.TotalVisibleMemorySize / 1MB, 1)
            $free = [math]::Round($_.FreePhysicalMemory / 1MB, 1)
            Write-Output ("Memoria: {0} GB livres de {1} GB" -f $free, $total)
        }
        Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object {
            $free = [math]::Round($_.FreeSpace / 1GB, 1)
            $size = [math]::Round($_.Size / 1GB, 1)
            Write-Output ("Disco {0} {1} GB livres de {2} GB" -f $_.DeviceID, $free, $size)
        }
        """;

    private const string RepairSystemFilesScript = """
        $ErrorActionPreference = 'Continue'
        Write-Output '=== DISM RestoreHealth ==='
        & DISM.exe /Online /Cleanup-Image /RestoreHealth
        Write-Output ("DISM codigo: {0}" -f $LASTEXITCODE)
        Write-Output '=== SFC scannow ==='
        & sfc.exe /scannow
        Write-Output ("SFC codigo: {0}" -f $LASTEXITCODE)
        $cbs = Join-Path $env:windir 'Logs\CBS\CBS.log'
        $dest = Join-Path $env:TEMP 'Ribanense-SFC-resumo.txt'
        if (Test-Path $cbs) {
            Select-String -Path $cbs -Pattern '\[SR\]' | ForEach-Object { $_.Line } | Set-Content -Path $dest -Encoding UTF8
            Write-Output ("Resumo SFC: {0}" -f $dest)
            Get-Content $dest -Tail 40
        } else {
            Write-Output 'CBS.log nao encontrado.'
        }
        """;

    private const string DiskScanScript = """
        $drive = $env:SystemDrive
        Write-Output ("Verificando {0} com chkdsk /scan" -f $drive)
        & chkdsk.exe $drive /scan
        exit $LASTEXITCODE
        """;

    private const string DiskScheduleScript = """
        $drive = $env:SystemDrive
        Write-Output ("Agendando chkdsk /f em {0}" -f $drive)
        $output = cmd.exe /c "echo Y| chkdsk $drive /f"
        $output | ForEach-Object { Write-Output $_ }
        Write-Output 'Reparo agendado. Reinicie o computador quando puder. Para cancelar um reinicio ja disparado: shutdown /a'
        """;

    private const string DiskScheduleRebootScript = """
        $drive = $env:SystemDrive
        Write-Output ("Agendando chkdsk /f em {0}" -f $drive)
        $output = cmd.exe /c "echo Y| chkdsk $drive /f"
        $output | ForEach-Object { Write-Output $_ }
        Write-Output 'O computador vai reiniciar em 30 segundos. Para cancelar: shutdown /a'
        & shutdown.exe /r /t 30 /c "Reparo do disco do Windows. Use shutdown /a para cancelar."
        """;

    private const string ComponentCleanupScript = """
        Write-Output 'DISM StartComponentCleanup (sem ResetBase)'
        & DISM.exe /Online /Cleanup-Image /StartComponentCleanup
        exit $LASTEXITCODE
        """;

    private const string ResetWindowsUpdateScript = """
        $ErrorActionPreference = 'Continue'
        $stamp = Get-Date -Format 'yyyyMMddHHmmss'
        $services = @('wuauserv', 'bits', 'cryptsvc', 'msiserver')
        foreach ($name in $services) {
            Write-Output ("Parando {0}" -f $name)
            Stop-Service -Name $name -Force -ErrorAction SilentlyContinue
        }
        $sd = Join-Path $env:windir 'SoftwareDistribution'
        $cat = Join-Path $env:windir 'System32\catroot2'
        if (Test-Path $sd) {
            Rename-Item -LiteralPath $sd -NewName ("SoftwareDistribution.old_" + $stamp) -ErrorAction SilentlyContinue
        }
        if (Test-Path $cat) {
            Rename-Item -LiteralPath $cat -NewName ("catroot2.old_" + $stamp) -ErrorAction SilentlyContinue
        }
        foreach ($name in @('cryptsvc', 'bits', 'wuauserv', 'msiserver')) {
            Write-Output ("Iniciando {0}" -f $name)
            Start-Service -Name $name -ErrorAction SilentlyContinue
        }
        Write-Output 'Windows Update resetado. Reinicie o computador e procure atualizacoes.'
        """;

    private const string UpdatePermissionsScript = """
        $ErrorActionPreference = 'Continue'
        $winsxs = Join-Path $env:windir 'WinSxS'
        $sd = Join-Path $env:windir 'SoftwareDistribution'
        Write-Output 'icacls WinSxS'
        & icacls.exe $winsxs /reset /t /c /q
        Write-Output 'icacls SoftwareDistribution'
        & icacls.exe $sd /reset /t /c /q
        Write-Output 'Permissoes restauradas. Reinicie o computador.'
        """;

    private const string ResetNetworkScript = """
        $ErrorActionPreference = 'Continue'
        Write-Output '=== ipconfig /all (antes) ==='
        & ipconfig.exe /all
        Write-Output '=== netsh winsock reset ==='
        & netsh.exe winsock reset
        Write-Output '=== netsh int ip reset ==='
        & netsh.exe int ip reset
        Write-Output '=== ipconfig /release ==='
        & ipconfig.exe /release
        Write-Output '=== ipconfig /renew ==='
        & ipconfig.exe /renew
        Write-Output '=== ipconfig /flushdns ==='
        & ipconfig.exe /flushdns
        Write-Output 'Pilha de rede redefinida. Reinicie o computador.'
        """;

    private const string SyncTimeScript = """
        $ErrorActionPreference = 'Continue'
        Start-Service w32time -ErrorAction SilentlyContinue
        & w32tm.exe /resync /rediscover
        & w32tm.exe /query /status
        """;

    private const string CleanTempScript = """
        $ErrorActionPreference = 'Continue'
        $targets = @($env:TEMP, (Join-Path $env:LOCALAPPDATA 'Temp')) | Select-Object -Unique
        $removed = 0
        foreach ($folder in $targets) {
            if (-not (Test-Path $folder)) { continue }
            Write-Output ("Limpando {0}" -f $folder)
            Get-ChildItem -LiteralPath $folder -Force -ErrorAction SilentlyContinue | ForEach-Object {
                try {
                    Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction Stop
                    $removed++
                } catch {
                    Write-Output ("Em uso, ignorado: {0}" -f $_.Name)
                }
            }
        }
        Write-Output ("Itens removidos: {0}" -f $removed)
        """;

    private const string RestartExplorerScript = """
        Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1
        Start-Process explorer.exe
        Write-Output 'Explorer reiniciado.'
        """;

    private const string StartMenuScript = """
        $ErrorActionPreference = 'Continue'
        Write-Output '1/5 Encerrando processos do menu Iniciar...'
        foreach ($name in @('StartMenuExperienceHost', 'ShellExperienceHost', 'SearchHost', 'TextInputHost')) {
            Stop-Process -Name $name -Force -ErrorAction SilentlyContinue
        }
        Write-Output '2/5 Limpando cache de estado do menu Iniciar...'
        $localState = Join-Path $env:LOCALAPPDATA 'Packages\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\LocalState'
        if (Test-Path -LiteralPath $localState) {
            Get-ChildItem -LiteralPath $localState -Force -ErrorAction SilentlyContinue |
                Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
        }
        Write-Output '3/5 Registrando pacotes da interface...'
        foreach ($pkg in @(
            'Microsoft.Windows.StartMenuExperienceHost',
            'Microsoft.Windows.ShellExperienceHost',
            'Microsoft.UI.Xaml.CBS',
            'MicrosoftWindows.Client.CBS')) {
            Get-AppxPackage -AllUsers $pkg -ErrorAction SilentlyContinue | ForEach-Object {
                $manifest = Join-Path $_.InstallLocation 'AppXManifest.xml'
                if (Test-Path -LiteralPath $manifest) {
                    Write-Output ("Registrando {0}" -f $_.PackageFullName)
                    Add-AppxPackage -DisableDevelopmentMode -Register $manifest -ErrorAction SilentlyContinue
                }
            }
        }
        Write-Output '4/5 Conferindo servicos AppXSvc e StateRepository...'
        foreach ($svc in @('AppXSvc', 'StateRepository')) {
            Start-Service -Name $svc -ErrorAction SilentlyContinue
        }
        Write-Output '5/5 Reiniciando o Explorer...'
        Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 2
        Start-Process explorer.exe
        Write-Output 'Menu Iniciar reparado. Teste o botao Iniciar.'
        """;

    private const string IconCacheScript = """
        $ErrorActionPreference = 'Continue'
        & ie4uinit.exe -show
        Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1
        $legacy = Join-Path $env:LOCALAPPDATA 'IconCache.db'
        if (Test-Path $legacy) { Remove-Item -LiteralPath $legacy -Force -ErrorAction SilentlyContinue }
        $explorerCache = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Explorer'
        if (Test-Path $explorerCache) {
            Get-ChildItem -LiteralPath $explorerCache -Force -ErrorAction SilentlyContinue |
                Where-Object { $_.Name -like 'iconcache*' -or $_.Name -like 'thumbcache*' } |
                Remove-Item -Force -ErrorAction SilentlyContinue
        }
        Start-Process explorer.exe
        Write-Output 'Cache de icones e miniaturas reconstruido.'
        """;

    private const string FontCacheScript = """
        $ErrorActionPreference = 'Continue'
        Stop-Service FontCache -Force -ErrorAction SilentlyContinue
        Stop-Service 'FontCache3.0.0.0' -Force -ErrorAction SilentlyContinue
        $paths = @(
            (Join-Path $env:windir 'ServiceProfiles\LocalService\AppData\Local\FontCache'),
            (Join-Path $env:LOCALAPPDATA 'FontCache')
        )
        foreach ($folder in $paths) {
            if (Test-Path $folder) {
                Get-ChildItem -LiteralPath $folder -Filter '*.dat' -Force -ErrorAction SilentlyContinue |
                    Remove-Item -Force -ErrorAction SilentlyContinue
            }
        }
        Start-Service FontCache -ErrorAction SilentlyContinue
        Start-Service 'FontCache3.0.0.0' -ErrorAction SilentlyContinue
        Write-Output 'Cache de fontes limpo.'
        """;

    private const string SearchIndexScript = """
        $ErrorActionPreference = 'Continue'
        Stop-Service WSearch -Force -ErrorAction SilentlyContinue
        $folder = Join-Path $env:ProgramData 'Microsoft\Search\Data\Applications\Windows'
        if (Test-Path $folder) {
            Get-ChildItem -LiteralPath $folder -Force -ErrorAction SilentlyContinue |
                Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
        }
        Start-Service WSearch -ErrorAction SilentlyContinue
        Write-Output 'Indice de pesquisa sera reconstruido em segundo plano. Isso pode levar horas.'
        """;

    private const string ReregisterStoreScript = """
        $ErrorActionPreference = 'Continue'
        Get-AppxPackage *WindowsStore* | ForEach-Object {
            $manifest = Join-Path $_.InstallLocation 'AppXManifest.xml'
            Write-Output ("Registrando {0}" -f $_.PackageFullName)
            Add-AppxPackage -DisableDevelopmentMode -Register $manifest
        }
        Write-Output 'Microsoft Store registrada de novo.'
        """;

    private const string DiagnoseWingetScript = """
        $pkg = Get-AppxPackage Microsoft.DesktopAppInstaller -ErrorAction SilentlyContinue
        if ($pkg) {
            Write-Output ("App Installer: {0}" -f $pkg.Version)
        } else {
            Write-Output 'App Installer: nao encontrado'
        }
        $cmd = Get-Command winget.exe -ErrorAction SilentlyContinue
        if ($cmd) {
            Write-Output ("winget: {0}" -f $cmd.Source)
            & winget.exe --version
        } else {
            Write-Output 'winget: nao encontrado no PATH'
        }
        """;

    private const string ReregisterAppInstallerScript = """
        $ErrorActionPreference = 'Continue'
        Get-AppxPackage -AllUsers Microsoft.DesktopAppInstaller | ForEach-Object {
            $manifest = Join-Path $_.InstallLocation 'AppXManifest.xml'
            Write-Output ("Registrando {0}" -f $_.PackageFullName)
            Add-AppxPackage -DisableDevelopmentMode -Register $manifest
        }
        Write-Output 'App Installer registrado de novo.'
        """;

    private const string PrintQueueScript = """
        $ErrorActionPreference = 'Continue'
        Stop-Service Spooler -Force -ErrorAction SilentlyContinue
        $folder = Join-Path $env:windir 'System32\spool\PRINTERS'
        if (Test-Path $folder) {
            Get-ChildItem -LiteralPath $folder -Force -ErrorAction SilentlyContinue |
                Remove-Item -Force -ErrorAction SilentlyContinue
        }
        Start-Service Spooler -ErrorAction SilentlyContinue
        Write-Output 'Fila de impressao limpa.'
        """;

    private const string AudioServicesScript = """
        $ErrorActionPreference = 'Continue'
        Restart-Service AudioEndpointBuilder -Force -ErrorAction SilentlyContinue
        Restart-Service Audiosrv -Force -ErrorAction SilentlyContinue
        Get-Service Audiosrv, AudioEndpointBuilder | Format-Table Name, Status, StartType -AutoSize
        """;

    private const string BluetoothScript = """
        $ErrorActionPreference = 'Continue'
        $names = @('bthserv', 'BluetoothUserService', 'BTAGService', 'BthAvctpSvc')
        foreach ($name in $names) {
            $svc = Get-Service -Name $name -ErrorAction SilentlyContinue
            if ($null -eq $svc) {
                Get-Service | Where-Object { $_.Name -like ($name + '*') } | ForEach-Object {
                    Write-Output ("Reiniciando {0}" -f $_.Name)
                    Restart-Service -Name $_.Name -Force -ErrorAction SilentlyContinue
                }
                continue
            }
            Write-Output ("Reiniciando {0}" -f $svc.Name)
            Restart-Service -Name $svc.Name -Force -ErrorAction SilentlyContinue
        }
        Get-Service bthserv -ErrorAction SilentlyContinue | Format-Table Name, Status, StartType -AutoSize
        """;

    private const string UsbDiagnoseScript = """
        Write-Output 'Suspensao seletiva USB no plano ativo:'
        & powercfg.exe /query SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226
        """;

    private const string UsbDisableScript = """
        $sub = '2a737441-1930-4402-8d77-b2bebba308a3'
        $setting = '48e6b7a6-50f5-4782-a5d4-53bb8f07e226'
        & powercfg.exe /SETACVALUEINDEX SCHEME_CURRENT $sub $setting 0
        & powercfg.exe /SETDCVALUEINDEX SCHEME_CURRENT $sub $setting 0
        & powercfg.exe /SETACTIVE SCHEME_CURRENT
        Write-Output 'Suspensao seletiva USB desligada no plano ativo.'
        """;

    private const string ComListScript = """
        $ErrorActionPreference = 'Continue'
        $ports = Get-PnpDevice -Class Ports -ErrorAction SilentlyContinue
        if (-not $ports) {
            Write-Output 'Nenhuma porta COM encontrada.'
            return
        }
        Write-Output '=== Presentes ==='
        $ports | Where-Object { $_.Present } | ForEach-Object {
            Write-Output ("{0} | {1} | {2}" -f $_.Status, $_.FriendlyName, $_.InstanceId)
        }
        Write-Output '=== Fantasmas / ocultas ==='
        $ghosts = $ports | Where-Object { -not $_.Present -or $_.Status -eq 'Unknown' }
        if (-not $ghosts) {
            Write-Output 'Nenhuma porta COM fantasma.'
        } else {
            $ghosts | ForEach-Object {
                Write-Output ("{0} | {1} | {2}" -f $_.Status, $_.FriendlyName, $_.InstanceId)
            }
        }
        """;

    private const string ComRemoveScript = """
        $ErrorActionPreference = 'Continue'
        $ghosts = Get-PnpDevice -Class Ports -ErrorAction SilentlyContinue |
            Where-Object { -not $_.Present -or $_.Status -eq 'Unknown' }
        if (-not $ghosts) {
            Write-Output 'Nenhuma porta COM fantasma para remover.'
            return
        }
        foreach ($dev in $ghosts) {
            Write-Output ("Removendo {0} [{1}]" -f $dev.FriendlyName, $dev.InstanceId)
            & pnputil.exe /remove-device $dev.InstanceId
        }
        Write-Output 'Remocao de fantasmas concluida.'
        """;

    private const string ComResetDbScript = """
        $ErrorActionPreference = 'Stop'
        $regPath = 'HKLM:\SYSTEM\CurrentControlSet\Control\COM Name Arbiter'
        if (-not (Test-Path $regPath)) {
            throw 'COM Name Arbiter nao encontrado.'
        }
        $backupDir = Join-Path $env:TEMP 'Ribanense-ComDB'
        New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
        $backup = Join-Path $backupDir ('ComDB-' + (Get-Date -Format 'yyyyMMddHHmmss') + '.reg')
        & reg.exe export 'HKLM\SYSTEM\CurrentControlSet\Control\COM Name Arbiter' $backup /y | Out-Null
        Write-Output ("Backup: {0}" -f $backup)
        $zero = [byte[]](0,0,0,0,0,0,0,0)
        Set-ItemProperty -Path $regPath -Name 'ComDB' -Value $zero -Type Binary -Force
        Write-Output 'ComDB zerado. Reinicie o computador e reconecte a balanca.'
        """;

    private const string RdpDiagnoseScript = """
        $ErrorActionPreference = 'Continue'
        function Get-Dword($path, $name) {
            try {
                $item = Get-ItemProperty -LiteralPath $path -Name $name -ErrorAction Stop
                return $item.$name
            } catch {
                return $null
            }
        }
        function Format-Flag($value, $blockedWhenOne) {
            if ($null -eq $value) { return 'nao configurado' }
            if ($blockedWhenOne -and [int]$value -eq 1) { return ("{0} (bloqueado)" -f $value) }
            return [string]$value
        }

        $session = $env:SESSIONNAME
        Write-Output ("Sessao: {0}" -f $session)
        if ($session -like 'RDP*') {
            Write-Output 'Este processo esta dentro de uma sessao remota. O rdpclip daqui e o que transfere o arquivo.'
        } else {
            Write-Output 'Sessao local. Se o arquivo falha no PC remoto, rode este diagnostico la dentro da area remota.'
        }

        $clips = @(Get-Process -Name rdpclip -ErrorAction SilentlyContinue)
        if ($clips.Count -eq 0) {
            Write-Output 'rdpclip.exe: nao esta em execucao nesta sessao.'
        } else {
            foreach ($p in $clips) {
                Write-Output ("rdpclip.exe: PID {0} sessao {1}" -f $p.Id, $p.SessionId)
            }
        }

        $term = Get-Service TermService -ErrorAction SilentlyContinue
        if ($term) {
            Write-Output ("TermService: {0}" -f $term.Status)
        }

        $policy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services'
        $rdpTcp = 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp'
        Write-Output ("Politica fDisableClip: {0}" -f (Format-Flag (Get-Dword $policy 'fDisableClip') $true))
        Write-Output ("Politica fDisableCdm: {0}" -f (Format-Flag (Get-Dword $policy 'fDisableCdm') $true))
        Write-Output ("RDP-Tcp fDisableClip: {0}" -f (Format-Flag (Get-Dword $rdpTcp 'fDisableClip') $true))
        Write-Output ("RDP-Tcp fDisableCdm: {0}" -f (Format-Flag (Get-Dword $rdpTcp 'fDisableCdm') $true))

        $tsclient = @(Get-PSDrive -PSProvider FileSystem -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayRoot -like '\\tsclient\*' })
        if ($tsclient.Count -eq 0) {
            Write-Output 'Unidades \\tsclient: nenhuma. Sem redirecionamento de unidade a copia de arquivo costuma falhar em silencio.'
        } else {
            foreach ($d in $tsclient) {
                Write-Output ("Unidade redirecionada: {0} -> {1}" -f $d.Name, $d.DisplayRoot)
            }
        }

        Write-Output ''
        Write-Output 'Quando so o icone chega e a janela de copia nao abre:'
        Write-Output '- o rdpclip anunciou o arquivo, mas o conteudo nao veio;'
        Write-Output '- texto pode continuar colando;'
        Write-Output '- arquivo acima de 2 GB falha em silencio: use \\tsclient\c em vez de Ctrl+C/Ctrl+V;'
        Write-Output '- no cliente, mstsc > Recursos Locais: marque Area de Transferencia e, em Mais, Unidades.'
        """;

    private const string RdpRestartClipScript = """
        $ErrorActionPreference = 'Continue'
        $session = $env:SESSIONNAME
        Write-Output ("Sessao: {0}" -f $session)
        $existing = @(Get-Process -Name rdpclip -ErrorAction SilentlyContinue)
        if ($existing.Count -eq 0) {
            Write-Output 'rdpclip.exe nao estava em execucao. Tentando iniciar mesmo assim.'
        } else {
            foreach ($p in $existing) {
                Write-Output ("Encerrando rdpclip.exe PID {0}" -f $p.Id)
                Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
            }
            Start-Sleep -Seconds 1
        }
        $exe = Join-Path $env:SystemRoot 'System32\rdpclip.exe'
        if (-not (Test-Path -LiteralPath $exe)) {
            throw 'rdpclip.exe nao encontrado em System32.'
        }
        Start-Process -FilePath $exe
        Start-Sleep -Seconds 1
        $alive = @(Get-Process -Name rdpclip -ErrorAction SilentlyContinue)
        if ($alive.Count -eq 0) {
            Write-Output 'rdpclip.exe nao subiu. Entre de novo na area remota e tente outra vez.'
        } else {
            Write-Output 'rdpclip.exe reiniciado. Copie o arquivo de novo e cole no destino.'
        }
        """;

    private const string RdpAllowFilesScript = """
        $ErrorActionPreference = 'Stop'
        $policy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services'
        $rdpTcp = 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp'
        $backupDir = Join-Path $env:TEMP 'Ribanense-RDP'
        New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
        $stamp = Get-Date -Format 'yyyyMMddHHmmss'
        if (Test-Path -LiteralPath $policy) {
            $backup = Join-Path $backupDir ("TerminalServices-Policies-$stamp.reg")
            & reg.exe export 'HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services' $backup /y | Out-Null
            Write-Output ("Backup: {0}" -f $backup)
        }
        $rdpBackup = Join-Path $backupDir ("RDP-Tcp-$stamp.reg")
        & reg.exe export 'HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' $rdpBackup /y | Out-Null
        Write-Output ("Backup: {0}" -f $rdpBackup)

        function Clear-Block($path, $name) {
            if (-not (Test-Path -LiteralPath $path)) { return }
            $current = $null
            try { $current = (Get-ItemProperty -LiteralPath $path -Name $name -ErrorAction Stop).$name } catch { }
            if ($null -eq $current) {
                Write-Output ("{0}\{1}: ja estava livre" -f $path, $name)
                return
            }
            if ([int]$current -eq 1) {
                Set-ItemProperty -LiteralPath $path -Name $name -Value 0 -Type DWord
                Write-Output ("{0}\{1}: 1 -> 0" -f $path, $name)
            } else {
                Write-Output ("{0}\{1}: {2} (sem bloqueio)" -f $path, $name, $current)
            }
        }

        Clear-Block $policy 'fDisableClip'
        Clear-Block $policy 'fDisableCdm'
        Clear-Block $rdpTcp 'fDisableClip'
        Clear-Block $rdpTcp 'fDisableCdm'
        Write-Output 'Desconecte e conecte de novo a area remota para valer. No cliente, marque Area de Transferencia e Unidades.'
        """;
}
