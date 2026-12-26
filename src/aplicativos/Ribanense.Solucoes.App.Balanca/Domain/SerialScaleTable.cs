using System.IO.Ports;

namespace Ribanense.Solucoes.App.Balanca.Domain;

/// <summary>
/// Tabela serial documentada de cada modelo. A varredura normal percorre só
/// estes candidatos, na ordem de fábrica/campo, em vez do produto cartesiano.
/// </summary>
public static class SerialScaleTable
{
    public static IReadOnlyList<int> CheckoutBaudRates { get; } =
        new[] { 1200, 2400, 4800, 9600, 14400, 19200, 38400, 56000, 57600, 115200 };

    public static IReadOnlyList<SerialConfig> CandidatesFor(string modelKey, string port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(port);
        string key = (modelKey ?? "").Trim().ToLowerInvariant();

        return key switch
        {
            "toledo" => Toledo(port),
            "filizola" => Filizola(port),
            "urano" or "uranopop" => Urano(port),
            "toledo2180" => Toledo2180(port),
            _ => Automatic(port),
        };
    }

    public static int RequestSettleMs(string? protocolKey)
    {
        string key = (protocolKey ?? "").Trim().ToLowerInvariant();
        return key is "urano" or "uranopop" ? 600 : 200;
    }

    private static IReadOnlyList<SerialConfig> Toledo(string port) =>
    [
        Cfg(port, 2400, 8, Parity.None, StopBits.One),
        Cfg(port, 4800, 8, Parity.None, StopBits.One),
        Cfg(port, 9600, 8, Parity.None, StopBits.One),
        Cfg(port, 2400, 8, Parity.Even, StopBits.One),
        Cfg(port, 4800, 8, Parity.Even, StopBits.One),
        Cfg(port, 9600, 8, Parity.Even, StopBits.One),
        Cfg(port, 2400, 7, Parity.Even, StopBits.One),
        Cfg(port, 4800, 7, Parity.Even, StopBits.One),
        Cfg(port, 9600, 7, Parity.Even, StopBits.One),
    ];

    private static IReadOnlyList<SerialConfig> Filizola(string port) =>
    [
        Cfg(port, 2400, 8, Parity.None, StopBits.One),
        Cfg(port, 4800, 8, Parity.None, StopBits.One),
        Cfg(port, 9600, 8, Parity.None, StopBits.One),
        Cfg(port, 19200, 8, Parity.None, StopBits.One),
        Cfg(port, 1200, 8, Parity.None, StopBits.One),
    ];

    private static IReadOnlyList<SerialConfig> Urano(string port) =>
    [
        Cfg(port, 9600, 8, Parity.None, StopBits.Two),
        Cfg(port, 9600, 8, Parity.None, StopBits.One),
    ];

    private static IReadOnlyList<SerialConfig> Toledo2180(string port) =>
    [
        Cfg(port, 9600, 8, Parity.None, StopBits.One),
        Cfg(port, 4800, 8, Parity.None, StopBits.One),
        Cfg(port, 2400, 8, Parity.None, StopBits.One),
    ];

    private static IReadOnlyList<SerialConfig> Automatic(string port) =>
    [
        Cfg(port, 2400, 8, Parity.None, StopBits.One),
        Cfg(port, 9600, 8, Parity.None, StopBits.One),
        Cfg(port, 4800, 8, Parity.None, StopBits.One),
        Cfg(port, 9600, 8, Parity.None, StopBits.Two),
    ];

    private static SerialConfig Cfg(string port, int baud, int dataBits, Parity parity, StopBits stop) =>
        new(port, baud, dataBits, parity, stop, Handshake.None, TimeoutMs: 3000);
}
