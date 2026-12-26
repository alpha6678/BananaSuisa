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
            RestorePoint(),
            EnvironmentReport(),
            RepairSystemFiles(),
            DiskHealth(),
            WmiRepository(),
            ComponentCleanup(),
            ResetWindowsUpdate(),
            RepairUpdatePermissions(),
            FlushDns(),
            RenewIp(),
            ResetNetworkStack(),
            SyncTime(),
            CleanTempFiles(),
            OpenDiskCleanup(),
            RestartExplorer(),
            RepairStartMenu(),
            RebuildIconCache(),
            ClearFontCache(),
            RebuildSearchIndex(),
            ResetStoreCache(),
            ReregisterStore(),
            RepairAppInstaller(),
            ClearPrintQueue(),
            RestartAudioServices(),
            RestartBluetooth(),
            DisableUsbSelectiveSuspend(),
            CleanComPorts(),
            RepairRdpFileTransfer(),
            BatteryReport(),
            EnergyReport(),
            SleepStudy(),
        };
    }

    private static CatalogScript RestorePoint() => new(
        id: "com.ribanense.scripts.restore-point",
        name: "Criar ponto de restauração",
        description: "Cria um ponto de restauração do Windows antes de reparos.",
        category: CategorySistema,
        details: "Usa Checkpoint-Computer. O Windows permite no máximo um ponto a cada 24 horas. Requer administrador.",
        requiresElevation: true,
        actions: new[]
        {
            Action("create", "Criar ponto", "Cria o ponto de restauração Ribanense Soluções.",
                () => Steps(Ps("Criar ponto de restauração", RestorePointScript, elevate: true))),
        });

    private static CatalogScript EnvironmentReport() => new(
        id: "com.ribanense.scripts.environment-report",
        name: "Relatório do ambiente",
        description: "Mostra Windows, build, usuário, PowerShell, WinGet, discos e memória.",
        category: CategorySistema,
        details: "Somente leitura. Funciona no Windows 10 e no Windows 11.",
        actions: new[]
        {
            Action("run", "Gerar relatório", "Coleta informações do computador sem alterar nada.",
                () => Steps(Ps("Relatório do ambiente", EnvironmentReportScript, elevate: false))),
        });

    private static CatalogScript RepairSystemFiles() => new(
        id: "com.ribanense.scripts.repair-system-files",
        name: "Reparar arquivos do sistema",
        description: "Executa DISM RestoreHealth e depois SFC, na ordem oficial da Microsoft.",
        category: CategorySistema,
        details: "DISM repara a imagem; o SFC usa essa imagem para restaurar arquivos protegidos. Pode demorar vários minutos. Ao final, exporta as linhas [SR] do CBS.log.",
        requiresElevation: true,
        actions: new[]
        {
            Action("repair", "Reparar agora", "DISM /RestoreHealth, sfc /scannow e resumo do CBS.log.",
                () => Steps(Ps("Reparar arquivos do sistema", RepairSystemFilesScript, elevate: true))),
        });

    private static CatalogScript DiskHealth() => new(
        id: "com.ribanense.scripts.disk-health",
        name: "Verificar disco do sistema",
        description: "Varre o disco online e, se precisar, agenda o reparo no próximo boot.",
        category: CategorySistema,
        details: "chkdsk /scan não exige reinício. O reparo com /f no disco do Windows é agendado e pede reinício.",
        requiresElevation: true,
        actions: new[]
        {
            Action("scan", "Verificar agora", "chkdsk /scan no disco do sistema, sem reiniciar.",
                () => Steps(Ps("Verificar disco (online)", DiskScanScript, elevate: true))),
            Action("schedule", "Agendar reparo", "Agenda chkdsk /f no próximo boot.",
                () => Steps(Ps("Agendar reparo do disco", DiskScheduleScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O reparo do disco do sistema só ocorre no próximo boot. Agendar agora?",
                requiresRestart: true,
                isDestructive: true),
            Action("schedule-reboot", "Agendar e reiniciar", "Agenda o reparo e reinicia em 30 segundos. Use shutdown /a para cancelar.",
                () => Steps(Ps("Agendar reparo e reiniciar", DiskScheduleRebootScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O computador vai reiniciar em 30 segundos para reparar o disco. Continuar? Para cancelar o reinício: shutdown /a",
                requiresRestart: true,
                isDestructive: true),
        });

    private static CatalogScript WmiRepository() => new(
        id: "com.ribanense.scripts.wmi",
        name: "Repositório WMI",
        description: "Verifica e, se preciso, recupera o repositório WMI.",
        category: CategorySistema,
        details: "A Microsoft recomenda verify, depois salvage. O reset é último recurso e pede confirmação extra.",
        requiresElevation: true,
        actions: new[]
        {
            Action("verify", "Verificar", "winmgmt /verifyrepository.",
                () => Steps(Cmd("Verificar repositório WMI", "winmgmt.exe", new[] { "/verifyrepository" }, elevate: true))),
            Action("salvage", "Recuperar", "winmgmt /salvagerepository se o repositório estiver inconsistente.",
                () => Steps(Cmd("Recuperar repositório WMI", "winmgmt.exe", new[] { "/salvagerepository" }, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A recuperação reconstrói o repositório WMI preservando o que ainda puder ser lido. Continuar?"),
            Action("reset", "Redefinir", "winmgmt /resetrepository. Último recurso.",
                () => Steps(Cmd("Redefinir repositório WMI", "winmgmt.exe", new[] { "/resetrepository" }, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Redefinir o WMI volta o repositório ao estado inicial e pode afetar programas que dependem dele. Continuar?",
                isDestructive: true),
        });

    private static CatalogScript ComponentCleanup() => new(
        id: "com.ribanense.scripts.winsxs",
        name: "Limpar componentes WinSxS",
        description: "Remove versões antigas de componentes do Windows.",
        category: CategorySistema,
        details: "Usa DISM StartComponentCleanup, sem /ResetBase, para ainda permitir desinstalar atualizações.",
        requiresElevation: true,
        actions: new[]
        {
            Action("cleanup", "Limpar agora", "DISM /StartComponentCleanup.",
                () => Steps(Ps("Limpar WinSxS", ComponentCleanupScript, elevate: true))),
        });

    private static CatalogScript ResetWindowsUpdate() => new(
        id: "com.ribanense.scripts.reset-windows-update",
        name: "Resetar Windows Update",
        description: "Para os serviços, renomeia o cache e religa o Windows Update.",
        category: CategoryWindowsUpdate,
        details: "Sequência da Microsoft Learn. As pastas viram .old_ com data/hora. Não apaga políticas de grupo nem WSUS. Reinício recomendado.",
        requiresElevation: true,
        requiresRestart: true,
        actions: new[]
        {
            Action("reset", "Resetar agora", "Reset padrão do Windows Update.",
                () => Steps(Ps("Resetar Windows Update", ResetWindowsUpdateScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Os serviços de atualização serão interrompidos e o cache será recriado. Continuar?",
                requiresRestart: true),
        });

    private static CatalogScript RepairUpdatePermissions() => new(
        id: "com.ribanense.scripts.update-permissions",
        name: "Reparar permissões de atualização",
        description: "Restaura as permissões de WinSxS e SoftwareDistribution.",
        category: CategoryWindowsUpdate,
        details: "Use se o reset do Windows Update falhar com acesso negado (0x80070005). Reinicie depois.",
        requiresElevation: true,
        requiresRestart: true,
        actions: new[]
        {
            Action("repair", "Reparar permissões", "icacls /reset em WinSxS e SoftwareDistribution.",
                () => Steps(Ps("Reparar permissões", UpdatePermissionsScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "As permissões das pastas de atualização serão restauradas ao padrão. Continuar?",
                requiresRestart: true),
        });

    private static CatalogScript FlushDns() => new(
        id: "com.ribanense.scripts.flush-dns",
        name: "Limpar cache DNS",
        description: "Esvazia o cache de resolução de nomes do Windows.",
        category: CategoryRede,
        details: "ipconfig /flushdns. Útil quando um site mudou de endereço e o Windows ainda guarda o antigo.",
        actions: new[]
        {
            Action("flush", "Limpar cache", "ipconfig /flushdns.",
                () => Steps(Cmd("Limpar cache DNS", "ipconfig.exe", new[] { "/flushdns" }, elevate: false))),
        });

    private static CatalogScript RenewIp() => new(
        id: "com.ribanense.scripts.renew-ip",
        name: "Renovar endereço IP",
        description: "Libera e renova o IP obtido por DHCP.",
        category: CategoryRede,
        details: "ipconfig /release e /renew. A conexão cai por alguns segundos.",
        actions: new[]
        {
            Action("renew", "Renovar IP", "Release e renew do DHCP.",
                () => Steps(
                    Cmd("Liberar IP", "ipconfig.exe", new[] { "/release" }, elevate: false),
                    Cmd("Renovar IP", "ipconfig.exe", new[] { "/renew" }, elevate: false)),
                requiresConfirmation: true,
                confirmationMessage: "A conexão de rede cai por alguns segundos. Continuar?"),
        });

    private static CatalogScript ResetNetworkStack() => new(
        id: "com.ribanense.scripts.reset-network",
        name: "Resetar pilha de rede",
        description: "Redefine Winsock e TCP/IP, depois renova o IP e limpa o DNS.",
        category: CategoryRede,
        details: "Sequência oficial da Microsoft. Antes do reset, o log grava ipconfig /all. Reinício obrigatório.",
        requiresElevation: true,
        requiresRestart: true,
        actions: new[]
        {
            Action("reset", "Resetar rede", "Backup textual, winsock, TCP/IP, renew e flushdns.",
                () => Steps(Ps("Resetar pilha de rede", ResetNetworkScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A pilha de rede será redefinida e o computador precisa reiniciar. Continuar?",
                requiresRestart: true,
                isDestructive: true),
        });

    private static CatalogScript SyncTime() => new(
        id: "com.ribanense.scripts.sync-time",
        name: "Sincronizar hora",
        description: "Força a sincronização do relógio com o servidor de horário.",
        category: CategoryRede,
        details: "Relógio errado quebra HTTPS, Microsoft Store e Windows Update. Requer administrador.",
        requiresElevation: true,
        actions: new[]
        {
            Action("sync", "Sincronizar", "Inicia w32time e executa w32tm /resync /rediscover.",
                () => Steps(Ps("Sincronizar hora", SyncTimeScript, elevate: true))),
        });

    private static CatalogScript CleanTempFiles() => new(
        id: "com.ribanense.scripts.clean-temp",
        name: "Limpar temporários do usuário",
        description: "Apaga arquivos da pasta TEMP do usuário.",
        category: CategoryDisco,
        details: "Não mexe em Windows.old nem em pastas do sistema. Arquivos em uso são ignorados.",
        actions: new[]
        {
            Action("clean", "Limpar agora", "Remove o conteúdo de %TEMP%.",
                () => Steps(Ps("Limpar temporários", CleanTempScript, elevate: false)),
                requiresConfirmation: true,
                confirmationMessage: "Os arquivos temporários do usuário serão apagados. Continuar?"),
        });

    private static CatalogScript OpenDiskCleanup() => new(
        id: "com.ribanense.scripts.disk-cleanup",
        name: "Abrir Limpeza de Disco",
        description: "Abre o cleanmgr no disco do sistema.",
        category: CategoryDisco,
        details: "No Windows 11 a Microsoft também recomenda Configurações > Sistema > Armazenamento. O cleanmgr continua disponível nos dois sistemas.",
        actions: new[]
        {
            Action("open", "Abrir Limpeza de Disco", "cleanmgr /d no disco do sistema.",
                () => Steps(new ShellCommandStep(
                    "Abrir Limpeza de Disco",
                    "cleanmgr.exe",
                    new[] { "/d", Environment.GetEnvironmentVariable("SystemDrive") ?? "C:" },
                    RequiresElevation: false,
                    ShowWindow: true))),
        });

    private static CatalogScript RestartExplorer() => new(
        id: "com.ribanense.scripts.restart-explorer",
        name: "Reiniciar o Explorer",
        description: "Reinicia a barra de tarefas e a área de trabalho.",
        category: CategoryInterface,
        details: "Útil quando a barra some ou o menu Iniciar trava. Não pede administrador.",
        actions: new[]
        {
            Action("restart", "Reiniciar Explorer", "Encerra e abre explorer.exe.",
                () => Steps(Ps("Reiniciar Explorer", RestartExplorerScript, elevate: false))),
        });

    private static CatalogScript RepairStartMenu() => new(
        id: "com.ribanense.scripts.start-menu",
        name: "Reparar o menu Iniciar",
        description: "Reinicia o host do menu Iniciar, limpa o cache de estado e registra de novo os pacotes da interface.",
        category: CategoryInterface,
        details: "Use quando o botão Iniciar não abre ou trava. A barra de tarefas some por alguns segundos. Requer administrador.",
        requiresElevation: true,
        actions: new[]
        {
            Action("repair", "Reparar menu Iniciar", "Encerra o host do Iniciar, limpa LocalState, registra os pacotes e religa o Explorer.",
                () => Steps(Ps("Reparar menu Iniciar", StartMenuScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O menu Iniciar e o Explorer serão reiniciados. Continuar?"),
        });

    private static CatalogScript RebuildIconCache() => new(
        id: "com.ribanense.scripts.icon-cache",
        name: "Reconstruir ícones e miniaturas",
        description: "Limpa o cache de ícones e thumbnails e reinicia o Explorer.",
        category: CategoryInterface,
        details: "Vale no Windows 10 e no Windows 11. A barra de tarefas some por alguns segundos.",
        actions: new[]
        {
            Action("rebuild", "Reconstruir cache", "ie4uinit, limpa iconcache/thumbcache e religa o Explorer.",
                () => Steps(Ps("Reconstruir cache de ícones", IconCacheScript, elevate: false)),
                requiresConfirmation: true,
                confirmationMessage: "O Explorer será reiniciado e o cache de ícones será apagado. Continuar?"),
        });

    private static CatalogScript ClearFontCache() => new(
        id: "com.ribanense.scripts.font-cache",
        name: "Limpar cache de fontes",
        description: "Reconstrói o cache de fontes do Windows.",
        category: CategoryInterface,
        details: "Para o serviço FontCache, apaga os .dat e religa o serviço. Requer administrador.",
        requiresElevation: true,
        actions: new[]
        {
            Action("clear", "Limpar cache", "Recria o cache de fontes.",
                () => Steps(Ps("Limpar cache de fontes", FontCacheScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "O cache de fontes será apagado e o serviço reiniciado. Continuar?"),
        });

    private static CatalogScript RebuildSearchIndex() => new(
        id: "com.ribanense.scripts.search-index",
        name: "Reconstruir índice de pesquisa",
        description: "Apaga o índice do Windows Search para ele ser recriado.",
        category: CategoryInterface,
        details: $"A reconstrução pode levar horas. Arquivo do índice neste sistema: {WindowsEnvironment.SearchIndexFileName} ({WindowsEnvironment.DisplayName}).",
        requiresElevation: true,
        actions: new[]
        {
            Action("rebuild", "Reconstruir índice", "Para WSearch, limpa os dados do índice e religa o serviço.",
                () => Steps(Ps("Reconstruir índice de pesquisa", SearchIndexScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A pesquisa do Windows fica incompleta até o índice ser refeito. Continuar?"),
        });

    private static CatalogScript ResetStoreCache() => new(
        id: "com.ribanense.scripts.store-cache",
        name: "Limpar cache da Microsoft Store",
        description: "Executa wsreset.exe, o comando oficial da Microsoft.",
        category: CategoryLoja,
        details: "Não apaga aplicativos nem a conta. A Store abre sozinha ao terminar.",
        actions: new[]
        {
            Action("reset", "Limpar cache", "wsreset.exe.",
                () => Steps(new ShellCommandStep(
                    "Limpar cache da Store",
                    "wsreset.exe",
                    Array.Empty<string>(),
                    RequiresElevation: false,
                    ShowWindow: true))),
        });

    private static CatalogScript ReregisterStore() => new(
        id: "com.ribanense.scripts.reregister-store",
        name: "Registrar de novo a Microsoft Store",
        description: "Registra novamente o pacote da Store para o usuário atual.",
        category: CategoryLoja,
        details: "Use se wsreset não bastar. Requer administrador.",
        requiresElevation: true,
        actions: new[]
        {
            Action("register", "Registrar Store", "Add-AppxPackage da Microsoft.WindowsStore.",
                () => Steps(Ps("Registrar Microsoft Store", ReregisterStoreScript, elevate: true))),
        });

    private static CatalogScript RepairAppInstaller() => new(
        id: "com.ribanense.scripts.app-installer",
        name: "Reparar App Installer / WinGet",
        description: "Registra de novo o App Installer, que fornece o comando winget.",
        category: CategoryLoja,
        details: "Atalho de diagnóstico. O reparo completo continua no Gestor WinGet.",
        requiresElevation: true,
        actions: new[]
        {
            Action("diagnose", "Diagnosticar", "Mostra se winget e o App Installer estão presentes.",
                () => Steps(Ps("Diagnosticar WinGet", DiagnoseWingetScript, elevate: false))),
            Action("register", "Registrar App Installer", "Re-registra Microsoft.DesktopAppInstaller.",
                () => Steps(Ps("Registrar App Installer", ReregisterAppInstallerScript, elevate: true))),
        });

    private static CatalogScript ClearPrintQueue() => new(
        id: "com.ribanense.scripts.print-queue",
        name: "Limpar fila de impressão",
        description: "Para o spooler, apaga trabalhos presos e religa o serviço.",
        category: CategoryDispositivos,
        details: "Sequência oficial da Microsoft para fila travada. Requer administrador.",
        requiresElevation: true,
        actions: new[]
        {
            Action("clear", "Limpar fila", "net stop spooler, limpa PRINTERS e net start spooler.",
                () => Steps(Ps("Limpar fila de impressão", PrintQueueScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Os trabalhos de impressão pendentes serão apagados. Continuar?"),
        });

    private static CatalogScript RestartAudioServices() => new(
        id: "com.ribanense.scripts.audio-services",
        name: "Reiniciar serviços de áudio",
        description: "Reinicia Windows Audio e o Audio Endpoint Builder.",
        category: CategoryDispositivos,
        details: "Correção leve. O reparo profundo de áudio continua no app Recuperação do Windows.",
        requiresElevation: true,
        actions: new[]
        {
            Action("restart", "Reiniciar serviços", "Reinicia Audiosrv e AudioEndpointBuilder.",
                () => Steps(Ps("Reiniciar serviços de áudio", AudioServicesScript, elevate: true))),
        });

    private static CatalogScript RestartBluetooth() => new(
        id: "com.ribanense.scripts.bluetooth",
        name: "Reiniciar Bluetooth",
        description: "Reinicia o serviço de suporte Bluetooth.",
        category: CategoryDispositivos,
        details: "A Microsoft recomenda reiniciar o Bluetooth Support Service quando o dispositivo cai ou não pareia.",
        requiresElevation: true,
        actions: new[]
        {
            Action("restart", "Reiniciar Bluetooth", "Reinicia bthserv e serviços correlatos.",
                () => Steps(Ps("Reiniciar Bluetooth", BluetoothScript, elevate: true))),
        });

    private static CatalogScript DisableUsbSelectiveSuspend() => new(
        id: "com.ribanense.scripts.usb-suspend",
        name: "Desligar suspensão seletiva USB",
        description: "Impede o Windows de desligar portas USB para economizar energia.",
        category: CategoryDispositivos,
        details: "Útil quando leitor, balança ou impressora USB some. Altera o plano de energia ativo.",
        requiresElevation: true,
        actions: new[]
        {
            Action("diagnose", "Diagnosticar", "Mostra o estado atual da suspensão seletiva USB.",
                () => Steps(Ps("Diagnosticar USB", UsbDiagnoseScript, elevate: false))),
            Action("disable", "Desligar suspensão", "Desativa USB selective suspend no plano ativo.",
                () => Steps(Ps("Desligar suspensão USB", UsbDisableScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "A suspensão seletiva USB será desligada no plano de energia atual. Continuar?"),
        });

    private static CatalogScript CleanComPorts() => new(
        id: "com.ribanense.scripts.com-ports",
        name: "Limpar portas COM fantasmas",
        description: "Lista portas COM ocultas, remove fantasmas e, se pedido, zera o mapa de números.",
        category: CategoryCheckout,
        details: "Complementa o Testador de Balanças. Zerar o ComDB renumera as portas e exige reinício. Faça isso só depois de ver a lista.",
        requiresElevation: true,
        actions: new[]
        {
            Action("list", "Listar portas", "Mostra portas COM presentes e fantasmas.",
                () => Steps(Ps("Listar portas COM", ComListScript, elevate: false))),
            Action("remove", "Remover fantasmas", "Remove dispositivos COM ocultos com pnputil.",
                () => Steps(Ps("Remover portas COM fantasmas", ComRemoveScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "As portas COM ocultas serão removidas. Continuar?"),
            Action("reset-comdb", "Zerar mapa COM", "Zera o ComDB. Reinício obrigatório.",
                () => Steps(Ps("Zerar COM Name Arbiter", ComResetDbScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Zerar o mapa COM renumera todas as portas seriais deste computador e exige reinício. Continuar?",
                requiresRestart: true,
                isDestructive: true),
        });

    private static CatalogScript RepairRdpFileTransfer() => new(
        id: "com.ribanense.scripts.rdp-files",
        name: "Transferir arquivo pela área remota",
        description: "Diagnostica e religa a cópia de arquivos na Área de Trabalho Remota quando só o ícone chega.",
        category: CategoryRemoto,
        details: "O RDP manda primeiro o nome e o ícone; o conteúdo só vem depois, pelo rdpclip. Sem diálogo e sem erro, o canal de arquivos travou, a unidade do cliente está bloqueada ou o arquivo passa de 2 GB. Rode o diagnóstico no PC remoto. No cliente, marque Área de Transferência e Unidades no mstsc e reconecte.",
        actions: new[]
        {
            Action("diagnose", "Diagnosticar", "Mostra sessão, rdpclip, políticas de clipboard/unidade e discos \\\\tsclient.",
                () => Steps(Ps("Diagnosticar transferência RDP", RdpDiagnoseScript, elevate: false))),
            Action("restart-clip", "Reiniciar área de transferência", "Encerra e abre de novo o rdpclip.exe desta sessão.",
                () => Steps(Ps("Reiniciar rdpclip", RdpRestartClipScript, elevate: false))),
            Action("allow-files", "Liberar cópia de arquivos", "Remove o bloqueio local de clipboard e de unidades da Área de Trabalho Remota.",
                () => Steps(Ps("Liberar arquivos no RDP", RdpAllowFilesScript, elevate: true)),
                requiresConfirmation: true,
                confirmationMessage: "Clipboard e unidades da Área de Trabalho Remota serão liberados neste computador. Uma política de domínio pode voltar a bloquear. Continuar?"),
        });

    private static CatalogScript BatteryReport() => ReportScript(
        "com.ribanense.scripts.battery-report",
        "Relatório de bateria",
        "Gera o relatório HTML de saúde e uso da bateria.",
        "powercfg /batteryreport. Em desktop sem bateria o relatório pode vir vazio.",
        "battery-report.html",
        "/batteryreport");

    private static CatalogScript EnergyReport() => ReportScript(
        "com.ribanense.scripts.energy-report",
        "Relatório de energia",
        "Observa o sistema por 60 segundos e gera o relatório de energia.",
        "powercfg /energy. Deixe o computador ocioso durante a medição. Requer administrador.",
        "energy-report.html",
        "/energy",
        extraArgs: new[] { "/duration", "60" });

    private static CatalogScript SleepStudy() => ReportScript(
        "com.ribanense.scripts.sleep-study",
        "Estudo de suspensão",
        "Gera o relatório SleepStudy dos últimos dias.",
        "powercfg /sleepstudy. Mais útil em notebooks com Modern Standby, comum no Windows 11.",
        "sleepstudy-report.html",
        "/sleepstudy");

    private static CatalogScript ReportScript(
        string id,
        string name,
        string description,
        string details,
        string fileName,
        string powercfgSwitch,
        string[]? extraArgs = null)
    {
        return new CatalogScript(
            id, name, description, CategoryEnergia, details,
            requiresElevation: true,
            actions: new[]
            {
                Action("run", "Gerar relatório", "Gera o HTML e abre no navegador.",
                    () =>
                    {
                        string output = Path.Combine(ReportsFolder(), fileName);
                        var args = new List<string> { powercfgSwitch, "/output", output };
                        if (extraArgs is not null) args.AddRange(extraArgs);
                        return Steps(
                            Cmd("Gerar " + name, "powercfg.exe", args, elevate: true),
                            Ps("Abrir relatório", $"Start-Process -FilePath '{EscapePs(output)}'", elevate: false));
                    }),
            });
    }

    private static ScriptAction Action(
        string id,
        string label,
        string description,
        Func<IReadOnlyList<ShellCommandStep>> buildSteps,
        bool requiresConfirmation = false,
        string? confirmationMessage = null,
        bool requiresRestart = false,
        bool isDestructive = false) =>
        new(id, label, description, buildSteps, requiresConfirmation, confirmationMessage, requiresRestart, isDestructive);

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
