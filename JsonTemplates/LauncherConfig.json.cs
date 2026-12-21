using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace PQLauncher.JsonTemplates
{
    public class LauncherConfig
    {
        [JsonConverter(typeof(PlatformSpecificConverter<String>))]
        public String launchermd5;

        [JsonConverter(typeof(PlatformSpecificConverter<String>))]
        public String selfupdate;

        [JsonConverter(typeof(PlatformSpecificConverter<Uri>))]
        public Uri launcher;

        [JsonConverter(typeof(PlatformSpecificConverter<Uri>))]
        public Uri customlist;

        public IDictionary<Uri, String> defaultmods;

        public IDictionary<String, ModConfig> mods;

        [JsonIgnore]
        public string jsonData;

        Uri m_address;
        
        public LauncherConfig(Uri address)
        {
            mods = new Dictionary<String, ModConfig>();
            m_address = address;
        }

        async public Task<bool> DownloadConfig()
        {
            var http = new HttpClient()
            {
                DefaultRequestVersion = HttpVersion.Version20,
            };

            try
            {
                string json = await http.GetStringAsync(m_address);
                jsonData = json;
                JsonConvert.PopulateObject(json, this);
            }
            catch (Exception ex)
            {
                if (!File.Exists(Path.Join(Platform.ConfigurationPath, "config.json")))
                {
                    return false;
                }
                
                jsonData = File.ReadAllText(Path.Join(Platform.ConfigurationPath, "config.json"));
                JsonConvert.PopulateObject(jsonData, this);
            }

            return await DownloadMods();
		}

        /// <summary>
        /// Download the mod at a given address and add it to the mods list for this config.
        /// </summary>
        /// <param name="address">Address of the mod's config.json file</param>
        /// <returns>If the download was successful</returns>
        async public Task<ModConfig> DownloadMod(string name, Uri address)
        {
            var http = new HttpClient()
            {
                DefaultRequestVersion = HttpVersion.Version20,
            };

            var cachePath = Path.Join(Platform.ConfigurationPath, "mod", name, "config");
            ModConfig config = null;
            try
            {
                string json = await http.GetStringAsync(address);
                config = JsonConvert.DeserializeObject<ModConfig>(json);
                lock (mods) {
                    mods.Add(config.name, config);
                }
                Settings.AddModification(config, address);

                // Save config to disk
                if (name == null)
                    cachePath = Path.Join(Platform.ConfigurationPath, "mod", config.name, "config");
                Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
                File.WriteAllText(cachePath, json);

                return config;
            }
            catch (Exception ex)
            {
                // Read from disk cache
                if (File.Exists(cachePath) && name != null)
                {
                    var json = File.ReadAllText(cachePath);
                    config = JsonConvert.DeserializeObject<ModConfig>(json);
                    lock (mods)
                    {
                        mods.Add(config.name, config);
                    }
                    Settings.AddModification(config, address);
                }
                else
                    return null;
                return config;
            }
        }

        /// <summary>
        /// Download the config files for the mods this launcher config contains. Does not
        /// call DownloadConfig() on the mods that are created.
        /// </summary>
        /// <returns>If the download was successful</returns>
        async public Task<bool> DownloadMods()
        {
            List<Task<ModConfig>> tasks = new List<Task<ModConfig>>();
            foreach (Uri address in defaultmods.Keys)
            {
                tasks.Add(DownloadMod(defaultmods[address], address));
            }
            foreach (var kvp in Settings.InstalledMods)
            {
                if (defaultmods.ContainsKey(kvp.Value))
                    continue;
                tasks.Add(DownloadMod(kvp.Key, kvp.Value));
            }

            //We're successful when all mods are downloaded successfully
            ModConfig[] results = await Task.WhenAll<ModConfig>(tasks.Where(x => x != null).ToArray());
            return !results.Contains(null);
        }
    }
}
