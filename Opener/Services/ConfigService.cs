using System;
using System.IO;
using System.Text.Json;
using Opener.Models;

namespace Opener.Services;

public interface IConfigService
{
    OpenerConfig GetConfig();
    void SaveConfig(OpenerConfig config);
    string GetDataFilePath();
    bool IsPortableMode();
}

public class ConfigService : IConfigService
{
    private readonly string _configDir;
    private readonly string _configPath;
    private OpenerConfig? _cachedConfig;
    
    public ConfigService()
    {
        var contextRoot = ExecutionContextHelper.GetExecutionContextPath();
        _configDir = Path.Combine(contextRoot, ".opener");
        _configPath = Path.Combine(_configDir, "config.json");
    }

    public OpenerConfig GetConfig()
    {
        if (_cachedConfig != null) return _cachedConfig;

        if (!File.Exists(_configPath))
        {
            _cachedConfig = new OpenerConfig();
            return _cachedConfig;
        }

        try
        {
            string json = File.ReadAllText(_configPath);
            _cachedConfig = JsonSerializer.Deserialize(json, ConfigJsonContext.Default.OpenerConfig) ?? new OpenerConfig();
            return _cachedConfig;
        }
        catch
        {
            _cachedConfig = new OpenerConfig();
            return _cachedConfig;
        }
    }

    public void SaveConfig(OpenerConfig config)
    {
        if (!Directory.Exists(_configDir))
        {
            Directory.CreateDirectory(_configDir);
        }

        string json = JsonSerializer.Serialize(config, ConfigJsonContext.Default.OpenerConfig);
        File.WriteAllText(_configPath, json);
        _cachedConfig = config;
    }

    public string GetDataFilePath()
    {
        var config = GetConfig();
        
        if (!string.IsNullOrEmpty(config.StorageLocation))
        {
            // Custom storage location (e.g. OneDrive)
            return config.StorageLocation;
        }

        // Default location
        var dataRoot = Environment.GetEnvironmentVariable("OPENER_DATA_DIR");
        var appData = string.IsNullOrWhiteSpace(dataRoot)
            ? GetDefaultDataRoot()
            : dataRoot;

        var folder = Path.Combine(appData, "Opener");
        return Path.Combine(folder, "opener.dat");
    }

    /// <summary>
    /// The per-user data folder, whether or not it exists yet. Without DoNotVerify, .NET returns
    /// "" for a missing folder (~/.local/share on a fresh or headless Linux), which put the
    /// vault under whatever directory `o` was run from.
    /// </summary>
    internal static string GetDefaultDataRoot()
    {
        var path = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        if (Path.IsPathFullyQualified(path))
        {
            return path;
        }

        var profile = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolderOption.DoNotVerify);
        if (!Path.IsPathFullyQualified(profile))
        {
            throw new InvalidOperationException(
                "Cannot find your home directory. Set OPENER_DATA_DIR to the folder for the vault.");
        }

        return Path.Combine(profile, ".local", "share");
    }

    public bool IsPortableMode()
    {
        return GetConfig().EncryptionMode.Equals("portable", StringComparison.OrdinalIgnoreCase);
    }
}
