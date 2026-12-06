using FSO.Client.Controllers;
using FSO.Client.Model.Archive;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Client.UI.Panels;
using FSO.Common;
using FSO.Common.Utils;
using FSO.Files.FSO;
using Newtonsoft.Json;
using RestSharp;
using System.IO.Compression;
using System.Security.Cryptography;

namespace FSO.Client.Utils
{
    internal class ArchiveServerFactory
    {
        private readonly ArchiveConfiguration Config;
        private readonly ConnectArchiveController Controller;
        private Action<bool> OnResult;

        public ArchiveServerFactory(ArchiveConfiguration config, ConnectArchiveController controller)
        {
            Config = config;
            Controller = controller;
        }

        public static ArchiveConfiguration GetQuickStartConfig()
        {
            var clientConfig = ClientArchiveConfiguration.Default;
            var config = clientConfig.ToHostConfig();

            config.Flags |= ArchiveConfigFlags.QuickStartDesirable;
            config.Flags &= ~ArchiveConfigFlags.QuickStartUndesirable;

            config.CityPort = 33101;
            config.LotPort = 34101;

            return config;
        }

        public ArchiveConfiguration GetConfig()
        {
            return Config;
        }

        private bool ValidateData(ArchiveManifest manifest, out string dir)
        {
            // Database should exist, Data directory should exist.
            // Doesn't validate that they make any sense right now...

            // This is allowed to use absolute paths right now. If users can download these from someone else, that should be changed.
            var dataFolder = Path.Combine(Path.GetDirectoryName(manifest.ActivePath), manifest.LocalDir);

            dir = null;

            if (dataFolder == null || dataFolder == "")
            {
                // Try the data/ subfolder.

                dataFolder = Path.Combine(Path.GetDirectoryName(manifest.ActivePath), "data");
            }

            if (dataFolder == null || !Directory.Exists(dataFolder))
            {
                return false;
            }

            dir = dataFolder;

            var dbFile = Path.Combine(dataFolder, "fsoarchive.db");

            return File.Exists(dbFile);
        }

        private bool ZipDataPresent(ArchiveManifest manifest, out string path)
        {
            var folder = Path.GetDirectoryName(manifest.ActivePath);

            path = Path.Combine(folder, "archive.zip");

            try
            {
                using (var file = ZipFile.OpenRead(path))
                {

                }
            }
            catch
            {
                return false;
            }

            return File.Exists(path);
        }

        private static string BytesToMiB(long bytes)
        {
            return $"{bytes / (1024f * 1024f):0.00} MiB";
        }

        private void ExtractArchive(ArchiveManifest manifest, string path, Action<bool> onResult)
        {
            string extractPath = Path.Combine(Path.GetDirectoryName(manifest.ActivePath), "data/");
            var extractor = new UIZipExtractDialog(null, path, extractPath);

            extractor.OnComplete += (result, error) =>
            {
                if (result)
                {
                    UIScreen.RemoveDialog(extractor);

                    manifest.LocalDir = "data/";
                    manifest.Save();

                    GameThread.SetTimeout(() =>
                    {
                        TryDelete(path);
                    }, 100);

                    Config.ArchiveDataDirectory = extractPath;
                    onResult(true);
                }
                else
                {
                    UIScreen.RemoveDialog(extractor);
                    onResult(false);
                }
            };

            extractor.Start<MultithreadedZipExtractor>();
            UIScreen.GlobalShowDialog(extractor, true);
        }

        private void RequestZipManifest(ArchiveManifest manifest, Action<bool> onResult)
        {
            Uri uri;
            try
            {
                uri = new Uri(manifest.ZipLocation);
            }
            catch
            {
                // TODO: dialog?
                onResult(false);
                return;
            }

            RSA crypto = UpdateController.TryGetCrypto(manifest.PublicKey);

            var manifestAlert =
                UIScreen.GlobalShowAlert(new UIAlertOptions
                {
                    Title = GameFacade.Strings.GetString("f128", "5"),
                    Message = GameFacade.Strings.GetString("f128", "346"),
                    Buttons = []
                }, true);

            var client = new RestClient();
            client.GetAsync(new RestRequest(manifest.ZipLocation)).ContinueWith((x) =>
            {
                string failReason = "345";
                if (!x.IsFaulted && !x.IsCanceled && x.Result.IsSuccessStatusCode)
                {
                    try
                    {
                        var result = JsonConvert.DeserializeObject<FSOArchiveSaveMetadata>(x.Result.Content);
                        var hash = Convert.FromBase64String(result.hash);

                        if (crypto.VerifyHash(hash, Convert.FromBase64String(result.signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                        {
                            // Looks good, start the download.
                            GameThread.InUpdate(() =>
                            {
                                UIScreen.RemoveDialog(manifestAlert);
                                RequestZipDownload(manifest, result.url, result.size, result.extractedSize, hash, onResult);
                            });
                            return;
                        }
                        else
                        {
                            failReason = "347";
                        }
                    }
                    catch
                    {
                        // Fall through to the false path.
                    }
                }

                GameThread.InUpdate(() =>
                {
                    UIScreen.RemoveDialog(manifestAlert);
                    UIScreen.GlobalShowAlert(new UIAlertOptions
                    {
                        Title = GameFacade.Strings.GetString("f128", "10"),
                        Message = GameFacade.Strings.GetString("f128", failReason),
                        Buttons = UIAlertButton.Ok()
                    }, true);

                    onResult(false);
                });
            });
        }

        private bool TryDelete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void RequestZipDownload(ArchiveManifest manifest, string zipUrl, long zipSize, long size, byte[] hash, Action<bool> onResult)
        {
            Uri uri;
            try
            {
                uri = new Uri(zipUrl);
            }
            catch
            {
                // TODO: dialog?
                onResult(false);
                return;
            }

            var basePath = Path.GetDirectoryName(manifest.ActivePath);
            var downloadPath = Path.Combine(basePath, "archive.zip");
            UIAlert alert = null;

            var startDownload = () =>
            {
                var downloader = new UIWebDownloaderDialog(GameFacade.Strings.GetString("f128", "5"),
                   [
                        new DownloadItem {
                            Url = zipUrl,
                            DestPath = downloadPath,
                            Name = manifest.Name
                        }
                   ]);

                downloader.OnComplete += (bool success, string failedFile = null) =>
                {
                    UIScreen.RemoveDialog(downloader);

                    if (zipSize != 0)
                    {
                        var info = new FileInfo(downloadPath);

                        if (info.Length != zipSize)
                        {
                            // Not valid. Delete the zip.
                            TryDelete(downloadPath);

                            UIScreen.GlobalShowAlert(new UIAlertOptions
                            {
                                Title = GameFacade.Strings.GetString("f128", "10"),
                                Message = GameFacade.Strings.GetString("f128", "344"),
                                Buttons = UIAlertButton.Ok()
                            }, true);
                            onResult(false);
                            return;
                        }
                    }

                    if (success && ZipDataPresent(manifest, out _))
                    {
                        if (hash != null)
                        {
                            var verifyAlert =
                                UIScreen.GlobalShowAlert(new UIAlertOptions
                                {
                                    Title = GameFacade.Strings.GetString("f128", "341"),
                                    Message = GameFacade.Strings.GetString("f128", "342"),
                                    Buttons = []
                                }, true);

                            Task.Run(() =>
                            {
                                byte[] dlHash;
                                using (FileStream fileStr = File.OpenRead(downloadPath))
                                {
                                    dlHash = SHA256.HashData(fileStr);
                                }

                                GameThread.InUpdate(() =>
                                {
                                    UIScreen.RemoveDialog(verifyAlert);

                                    if (Convert.ToBase64String(hash) != Convert.ToBase64String(dlHash))
                                    {
                                        // Not valid. Delete the zip.
                                        TryDelete(downloadPath);

                                        UIScreen.GlobalShowAlert(new UIAlertOptions
                                        {
                                            Title = GameFacade.Strings.GetString("f128", "10"),
                                            Message = GameFacade.Strings.GetString("f128", "343"),
                                            Buttons = UIAlertButton.Ok()
                                        }, true);
                                        onResult(false);
                                        return;
                                    }

                                    ExtractArchive(manifest, downloadPath, onResult);
                                });
                            });
                            return;
                        }
                        else
                        {
                            ExtractArchive(manifest, downloadPath, onResult);
                        }
                    }
                    else
                    {
                        UIScreen.GlobalShowAlert(new UIAlertOptions
                        {
                            Title = GameFacade.Strings.GetString("f128", "10"),
                            Message = GameFacade.Strings.GetString("f128", "11"),
                            Buttons = UIAlertButton.Ok()
                        }, true);

                        onResult(false);
                    }
                };
                GameThread.NextUpdate(y => UIScreen.GlobalShowDialog(downloader, true));
            };

            long warningSpace = zipSize + size;

            alert = UIScreen.GlobalShowAlert(new UIAlertOptions
            {
                Title = GameFacade.Strings.GetString("f128", "1"),
                Message = GameFacade.Strings.GetString("f128", "2", [manifest.Name, uri.Host, BytesToMiB(zipSize), BytesToMiB(size)]),
                Width = 500,
                Buttons = UIAlertButton.YesNo(x =>
                {
                    UIScreen.RemoveDialog(alert);
                    var info = new DriveInfo(Path.GetFullPath(basePath));
                    if (info.AvailableFreeSpace < warningSpace)
                    {
                        UIAlert alert = null;

                        alert = UIScreen.GlobalShowAlert(new()
                        {
                            Title = GameFacade.Strings.GetString("f128", "154"),
                            Message = GameFacade.Strings.GetString("f128", "153", [BytesToMiB(warningSpace), BytesToMiB(info.AvailableFreeSpace)]),
                            Buttons = UIAlertButton.YesNo(x =>
                            {
                                UIScreen.RemoveDialog(alert);

                                startDownload();
                            },
                            x =>
                            {
                                UIScreen.RemoveDialog(alert);

                                onResult(false);
                            })
                        }, true);
                    }
                    else
                    {
                        startDownload();
                    }
                },
                x =>
                {
                    GameThread.NextUpdate(state =>
                    {
                        UIScreen.RemoveDialog(alert);
                        onResult(false);
                    });
                })
            }, true);
        }

        private void RequestDownload(ArchiveManifest manifest, Action<bool> onResult)
        {
            // When PublicKey is present, the ZipLocation actually points to a manifest with a zip url, signed hash and sizes.
            // This allows the target zip to be swapped out, while still verifying the source is the same.

            if (!string.IsNullOrEmpty(manifest.PublicKey))
            {
                RequestZipManifest(manifest, onResult);
            }
            else
            {
                _ = long.TryParse(manifest.ZipSize, out long zipSize);
                _ = long.TryParse(manifest.Size, out long size);

                byte[] hash = string.IsNullOrEmpty(manifest.ZipHash) ? null : Convert.FromBase64String(manifest.ZipHash);

                RequestZipDownload(manifest, manifest.ZipLocation, zipSize, size, hash, onResult);
            }
        }

        public void Start(Action<bool> onResult)
        {
            var manifests = ArchiveSaves.ListManifests();

            var clientConfig = ClientArchiveConfiguration.Default;
            var name = clientConfig.SelectedArchiveName;
            var selected = manifests.FirstOrDefault((item) => item.Name == name);

            if (selected == null)
            {
                // Nothing to start?
                onResult(false);
            }
            else
            {
                Start(selected, onResult);
            }
        }

        public void Start(ArchiveManifest manifest, Action<bool> onResult)
        {
            Prepare(manifest, (success) =>
            {
                if (!success)
                {
                    onResult(false);
                    return;
                }

                StartWithConfig(onResult);
            });
        }

        public void Prepare(ArchiveManifest manifest, Action<bool> onResult)
        {
            if (ValidateData(manifest, out string dir))
            {
                Config.ArchiveDataDirectory = dir;
                Config.LoadEvents();
                onResult(true);
            }
            else
            {
                if (ZipDataPresent(manifest, out string zipPath))
                {
                    ExtractArchive(manifest, zipPath, onResult);
                }
                else
                {
                    // Don't have anything - need to ask the user to download.

                    RequestDownload(manifest, onResult);
                }
            }
        }

        private async Task<bool> TryUPnP()
        {
            var cityNat = new NatPuncher("FreeSO Archive City Server");

            var cityResult = await cityNat.NatPunch(33101, 1, 10);

            if (cityResult == 0 || cityResult == ushort.MaxValue)
            {
                return false;
            }

            var lotNat = new NatPuncher("FreeSO Archive Lot Server", cityNat);

            var lotResult = await lotNat.NatPunch(34101, 1, 10);

            if (lotResult == 0 || lotResult == ushort.MaxValue)
            {
                cityNat.Dispose();
                return false;
            }

            Config.CityPort = cityResult;
            Config.LotPort = lotResult;
            Config.Disposables = new IDisposable[] { cityNat, lotNat };

            return true;
        }

        private void StartWithConfig(Action<bool> onResult)
        {
            if (Config.Flags.HasFlag(ArchiveConfigFlags.UPnP) && !Config.Flags.HasFlag(ArchiveConfigFlags.Offline))
            {
                var alert = UIScreen.GlobalShowAlert(new UIAlertOptions
                {
                    Title = GameFacade.Strings.GetString("f128", "14"),
                    Message = GameFacade.Strings.GetString("f128", "15"),
                    Buttons = new UIAlertButton[0]
                }, true);

                Task.Run(TryUPnP).ContinueWith(x =>
                {
                    bool result = x.Result;

                    GameThread.NextUpdate(state =>
                    {
                        UIScreen.RemoveDialog(alert);
                        if (result)
                        {
                            Controller.CreateServer(Config);
                        }
                        else
                        {
                            // UPnP failed. Get the user to disable it.
                            onResult(false);
                            UIAlert.Alert(GameFacade.Strings.GetString("f128", "16"), GameFacade.Strings.GetString("f128", "17"), true);
                        }
                    });
                });
            }
            else
            {
                Controller.CreateServer(Config);
            }
        }
    }
}
