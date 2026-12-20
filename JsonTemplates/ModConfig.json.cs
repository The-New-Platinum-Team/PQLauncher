using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace PQLauncher.JsonTemplates
{
    public class ModConfig
    {
        public String name;
        public String gamename;
        public String shortname;
        public Uri image;
        public Uri background;
        [JsonConverter(typeof(DownloadedPlatformSpecificConverter<JObject>))]
        public DownloadedField<JObject> prunelist;
        [JsonConverter(typeof(DownloadedPlatformSpecificConverter<IDictionary<String, Uri>>))]
        public DownloadedField<IDictionary<String, Uri>> packages;
        [JsonConverter(typeof(DownloadedPlatformSpecificConverter<JObject>))]
        public DownloadedField<JObject> listing;
        [JsonConverter(typeof(DownloadedConverter<IDictionary<String, String>>))]
        public DownloadedField<IDictionary<String, String>> conversions;
        [JsonConverter(typeof(DownloadedConverter<IDictionary<String, String>>))]
        public DownloadedField<IDictionary<String, String>> migrations;
        [JsonConverter(typeof(DownloadedConverter<IDictionary<String, String>>))]
        public DownloadedField<IDictionary<String, String>> searches;
        public String prefsfile;
        public String lineending;
        public String opensub;
        public String rootname;
        public String title;
        [JsonConverter(typeof(DownloadedPlatformSpecificConverter<string>))]
        public DownloadedField<string> news;
        [JsonConverter(typeof(DownloadedConverter<string>))]
        public DownloadedField<string> changelog;
        public String doconsolepost;
        public Uri consolepost;
        public String consoleposttitle;
        public String consolepostmessage;
        public String consolepostattachmentname;
        public String consolepostattachmentfile;
        public String offlinetitle;
        public String offlinemessage;
        public String docopyprefs;
        public String copyprefsask;
        public String copyposttitle;
        public String copyprefsmessage;
        public IDictionary<String, String> copydata;
        [JsonConverter(typeof(PlatformSpecificConverter<String>))]
        public String launchpath;

        public IDictionary<String, ModPackage> modPackages;

        [JsonIgnore]
        private Bitmap downloadedImage = null;
        [JsonIgnore]
        private Bitmap downloadedBackground = null;

        /// <summary>
        /// Download all the DownloadedField config options (task)
        /// </summary>
        /// <returns></returns>
        async public Task<bool> DownloadConfig()
        {
            var cacheDir = Path.Join(Platform.ConfigurationPath, "mod", name);
            bool[] results = await Task.WhenAll<bool>(
                prunelist.Download(cacheDir),
                packages.Download(cacheDir),
                listing.Download(cacheDir),
                conversions.Download(cacheDir),
                migrations.Download(cacheDir),
                searches.Download(cacheDir)
            );

            if (results.Contains(false))
            {
                return false;
            }

            modPackages = new Dictionary<String, ModPackage>();
            return FindPackages(listing.value, "");
        }

        async public Task<Bitmap> DownloadImage()
        {
            if (downloadedImage != null)
                return downloadedImage;
            if (image == null)
                return (downloadedImage = new WriteableBitmap(new Avalonia.PixelSize(200, 200), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
            var savePath = Path.Join(Platform.ConfigurationPath, "mod", name, "icon");
            Directory.CreateDirectory(Path.GetDirectoryName(savePath));
            var httpClient = new HttpClient();
            try
            {
                var resp = await httpClient.GetAsync(image);
                if (resp.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    var data = await resp.Content.ReadAsByteArrayAsync();
                    // Save it!
                    File.WriteAllBytes(savePath, data);
                    using var ms = new MemoryStream(data);
                    return (downloadedImage = new Bitmap(ms));
                }
                else
                {
                    // Try to see if we can load from saved disk cache
                    if (File.Exists(savePath))
                    {
                        using var ms = new MemoryStream(File.ReadAllBytes(savePath));
                        return (downloadedImage = new Bitmap(ms));
                    }
                    return (downloadedImage = new WriteableBitmap(new Avalonia.PixelSize(200, 200), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
                }
            }
            catch (Exception)
            {
                // Try to see if we can load from saved disk cache
                if (File.Exists(savePath))
                {
                    using var ms = new MemoryStream(File.ReadAllBytes(savePath));
                    return (downloadedImage = new Bitmap(ms));
                }
                return (downloadedImage = new WriteableBitmap(new Avalonia.PixelSize(200, 200), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
            }
        }

        async public Task<Bitmap> DownloadBackground()
        {
            if (downloadedBackground != null)
                return downloadedBackground;
            if (background == null)
                return (downloadedBackground = new WriteableBitmap(new Avalonia.PixelSize(200, 200), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));

            var savePath = Path.Join(Platform.ConfigurationPath, "mod", name, "background");

            Directory.CreateDirectory(Path.GetDirectoryName(savePath));

            var httpClient = new HttpClient();
            try
            {
                var resp = await httpClient.GetAsync(background);
                if (resp.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    var data = await resp.Content.ReadAsByteArrayAsync();
                    // Save it!
                    File.WriteAllBytes(savePath, data);
                    using var ms = new MemoryStream(data);
                    return (downloadedBackground = new Bitmap(ms));
                }
                else
                {
                    // Try to see if we can load from saved disk cache
                    if (File.Exists(savePath))
                    {
                        using var ms = new MemoryStream(File.ReadAllBytes(savePath));
                        return (downloadedImage = new Bitmap(ms));
                    }
                    return (downloadedBackground = new WriteableBitmap(new Avalonia.PixelSize(200, 200), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
                }
            }
            catch (Exception)
            {
                // Try to see if we can load from saved disk cache
                if (File.Exists(savePath))
                {
                    using var ms = new MemoryStream(File.ReadAllBytes(savePath));
                    return (downloadedImage = new Bitmap(ms));
                }
                return (downloadedBackground = new WriteableBitmap(new Avalonia.PixelSize(200, 200), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
            }
        }

        public bool IsInstalled
        {
            get
            {
                if (!Settings.InstallationPaths.TryGetValue(name, out string gamePath))
                {
                    var suffix = "";
                    if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                        suffix = ".app";
                    gamePath = Path.Join(Platform.DefaultInstallationPath, gamename + suffix);
                }
                var executablePath = launchpath.TrimStart('/');

                var fullPath = Path.Join(gamePath, executablePath);
                return File.Exists(fullPath);
            }
        }

        bool FindPackages(JObject root, string path = "")
        {
            foreach (JToken token in root.Properties())
            {
                if (token is JProperty)
                {
                    JProperty prop = token as JProperty;
                    if (prop.Value.Type == JTokenType.String && prop.Name == "md5")
                    {
                        //It's a file
                        string md5 = prop.Value.ToString();
                        string package = root["package"].ToString();

                        if (!modPackages.ContainsKey(package))
                        {
                            AddModPackage(package);
                        }
                        if (!modPackages[package].AddFile(path, md5))
                        {
                            return false;
                        }
                    }
                    else if (prop.Value is JObject)
                    {
                        FindPackages(prop.Value as JObject, path + "/" + prop.Name);
                    }
                }
            }
            return true;
        }

        void AddModPackage(string name)
        {
            //Find the address
            Uri address = packages.value[name + ".zip"];
            //And add the package
            ModPackage package = new ModPackage(name, address);
            modPackages.Add(name, package);
        }
    }
}
