using System.IO;
using System.Xml.Linq;
using AlbertFpsOptimizer.Models;

namespace AlbertFpsOptimizer.Services;

public sealed class ClientPresetService
{
    public record DetectedClientConfig(
        string ClientLabel,
        string GlobalSettingsXmlPath,
        bool HasGlobalSettingsXml,
        string? BootstrapperSettingsJsonPath,
        bool HasBootstrapperConfig);

    public DetectedClientConfig DetectClientConfiguration(RobloxTargetInfo? target)
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string globalXml = Path.Combine(localAppData, "Roblox", "GlobalBasicSettings_13.xml");

        string label = target?.LauncherName ?? "Roblox Oficial";
        string? bootstrapperJson = null;

        string[] straps = ["Corestrap", "Bloxstrap", "Fishstrap"];
        foreach (string strap in straps)
        {
            string candidate = Path.Combine(localAppData, strap, "Settings.json");
            if (File.Exists(candidate))
            {
                if (string.Equals(label, strap, StringComparison.OrdinalIgnoreCase) || bootstrapperJson == null)
                {
                    bootstrapperJson = candidate;
                    if (string.IsNullOrWhiteSpace(target?.ExecutablePath))
                    {
                        label = strap;
                    }
                }
            }
        }

        return new DetectedClientConfig(
            label,
            globalXml,
            File.Exists(globalXml),
            bootstrapperJson,
            bootstrapperJson != null);
    }

    /// <summary>
    /// Aplica apenas preferências oficiais conservadoras no GlobalBasicSettings_13.xml (Qualidade salva nível 3 e cap de FPS fluido),
    /// criando backup .bak antes e NUNCA injetando FFlags ilegais ou alterando presets do Corestrap/Bloxstrap sem permissão.
    /// </summary>
    public bool ApplyConservativeOfficialGraphicsPreset(
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        DetectedClientConfig cfg = DetectClientConfiguration(null);
        if (!cfg.HasGlobalSettingsXml)
        {
            log(LogLevel.Warning, "Arquivo GlobalBasicSettings_13.xml ainda não existe (abra o Roblox uma vez primeiro). Nenhuma alteração feita.");
            return false;
        }

        try
        {
            string backupDir = Path.Combine(backup.BackupRootDirectory, "ClientPresets");
            Directory.CreateDirectory(backupDir);
            string backupPath = Path.Combine(backupDir, $"GlobalBasicSettings_13_{DateTime.Now:yyyyMMdd_HHmmss}.xml.bak");
            File.Copy(cfg.GlobalSettingsXmlPath, backupPath, overwrite: true);
            log(LogLevel.Info, $"Backup das configurações gráficas do cliente salvo em: {backupPath}");

            XDocument doc = XDocument.Load(cfg.GlobalSettingsXmlPath);
            XElement? props = doc.Descendants("Properties").FirstOrDefault();
            if (props == null)
            {
                log(LogLevel.Warning, "Formato inesperado em GlobalBasicSettings_13.xml. Preset cancelado por segurança.");
                return false;
            }

            // Ajusta apenas opções oficiais do menu de configurações do Roblox (Qualidade Manual = 3/10 para PCs modestos/intermediários)
            SetOrUpdateTokenOrIntElement(props, "token", "SavedQualityLevel", "3");
            SetOrUpdateTokenOrIntElement(props, "int", "GraphicsQualityLevel", "3");

            // Caso o cliente oficial possua FramerateCap nativo no XML, ajusta para 144 FPS estável se estiver travado em 60
            XElement? fpsCap = props.Elements("int").FirstOrDefault(e => (string?)e.Attribute("name") == "FramerateCap");
            if (fpsCap != null && int.TryParse(fpsCap.Value, out int currentCap) && currentCap <= 60)
            {
                fpsCap.Value = "144";
            }

            doc.Save(cfg.GlobalSettingsXmlPath);
            log(LogLevel.Success, "Preset gráfico conservador oficial aplicado (Qualidade Manual 3/10 • Zero FFlags ilegais • Settings.json preservado).");
            return true;
        }
        catch (Exception ex)
        {
            log(LogLevel.Error, $"Erro ao aplicar preset gráfico oficial: {ex.Message}");
            return false;
        }
    }

    private static void SetOrUpdateTokenOrIntElement(XElement propertiesNode, string tagName, string attrName, string newValue)
    {
        XElement? existing = propertiesNode
            .Elements()
            .FirstOrDefault(e => string.Equals((string?)e.Attribute("name"), attrName, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            existing.Value = newValue;
        }
        else
        {
            var created = new XElement(tagName, new XAttribute("name", attrName), newValue);
            propertiesNode.Add(created);
        }
    }
}
