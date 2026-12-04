using FSO.Client.Controllers;
using FSO.Client.Regulators;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Client.UI.Panels;
using FSO.Common.Rendering.Framework.IO;
using FSO.Common.Rendering.Framework.Model;
using FSO.Common.Utils;
using FSO.UI.Controls;
using FSO.UI.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Net;
using System.Net.NetworkInformation;

namespace FSO.Client.UI.Archive
{
    internal class UIArchiveHostInformation : UIArchiveDialog
    {
        private enum ArchiveServerType : int
        {
            ThisClient,
            OtherClient,
            Dedicated,
            Offline
        }

        public UIVBoxContainer Container;
        public UILabel ServerTypeLabel;
        public UILabel ServerWarningLabel;
        public UIButton ShowIPButton;
        public UIButton DiscordButton;

        public UIHBoxContainer PublicIPContainer;
        public UILabel PublicIPLabel;

        private ArchiveServerType ServerType;
        private Texture2D CopyButtonTexture;
        private TextStyle TitleStyle;
        private TextStyle InterfaceStyle;
        private TextStyle CopyStyle;

        private string Port;

        public UIArchiveHostInformation(CoreGameScreenController controller) : base(UIDialogStyle.Close, false)
        {
            Caption = GetString("19");
            var ui = Content.Content.Get().CustomUI;
            CopyButtonTexture = ui.Get("chat_cat.png").Get(GameFacade.GraphicsDevice);

            TitleStyle = TextStyle.DefaultLabel.Clone();
            TitleStyle.Color = Color.White;
            TitleStyle.Shadow = true;
            TitleStyle.Size = 15;

            InterfaceStyle = TextStyle.DefaultLabel.Clone();
            InterfaceStyle.Color = new Color(new Vector3(0.7f));

            CopyStyle = TextStyle.DefaultLabel.Clone();
            CopyStyle.Size = 8;
            CopyStyle.Shadow = true;

            DiscordButton = new UIButton(ui.Get("archive_discord.png").Get(GameFacade.GraphicsDevice));
            DiscordButton.OnButtonClick += EnableDiscord;

            Add(DiscordButton);

            UpdateDiscordButtonState();

            var addr = controller.ArchiveHost.CityAddress;
            int colonInd = addr.LastIndexOf(':');
            Port = colonInd == -1 ? ":33101" : addr.Substring(colonInd);

            var warningStyle = TextStyle.DefaultLabel.Clone();
            warningStyle.Size--;
            warningStyle.Color = new Color(255, 122, 77);

            var serverType = GetServerType(controller);
            ServerType = serverType;

            var vbox = new UIVBoxContainer()
            {
                HorizontalAlignment = UIContainerHorizontalAlignment.Center
            };
            vbox.Position = new Vector2(20, 45);

            vbox.Add(ServerTypeLabel = new UILabel()
            {
                Caption = GetString((20 + (int)serverType).ToString()),
                Wrapped = true,
            });

            if (serverType < ArchiveServerType.Dedicated)
            {
                vbox.Add(ServerWarningLabel = new UILabel()
                {
                    Caption = GetString("24"),
                    CaptionStyle = warningStyle
                });
            }

            if (serverType < ArchiveServerType.Offline)
            {
                vbox.Add(new UISpacer(1, 8));

                vbox.Add(ShowIPButton = new UIButton()
                {
                    Caption = GetString("25")
                });

                ShowIPButton.OnButtonClick += ShowIPs;
            }

            Add(vbox);

            Container = vbox;

            RecalculateSize();

            Background.BlockInput();
        }

        private void UpdateDiscordButtonState()
        {
            var notOwner = UIScreen.Current.FindController<CoreGameScreenController>().ArchiveHost.ConnectType == ConnectArchiveType.DiscordRpc;
            var disabled = DiscordRpcEngine.PublicArchive || notOwner;
                
            DiscordButton.Tooltip = GetString(notOwner ? "340" : (disabled ? "112" : "110"));
            DiscordButton.Disabled = disabled;
        }

        private void EnableDiscord(UIElement button)
        {
            var items = new List<UIContextMenuItem>();

            if (ServerType == ArchiveServerType.ThisClient)
            {
                items.Add(new UIContextMenuItem(GetString("339"), () =>
                {
                    DiscordButton.Disabled = true;

                    DetermineMyPublicIp().ContinueWith((task) =>
                    {
                        GameThread.InUpdate(() =>
                        {
                            if (task.IsCanceled || task.IsFaulted)
                            {
                                UIAlert.Alert("", GetString("119"), true);
                            }
                            else
                            {
                                DiscordRpcEngine.SetArchiveAddress(AddPort(task.Result), "(server joinable)");
                                UIAlert.Alert(GetString("110"), GetString("111"), true);
                            }

                            UpdateDiscordButtonState();
                        });
                    });
                }));

                // Add network interfaces
                NetworkInterface[] network = NetworkInterface.GetAllNetworkInterfaces();

                foreach (NetworkInterface intf in network)
                {
                    var props = intf.GetIPProperties();
                    foreach (var unicast in props.UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        {
                            var ip = unicast.Address.ToString();

                            if (ip == "127.0.0.1")
                            {
                                // Not really useful to know the loopback.
                                continue;
                            }

                            var fullIp = AddPort(ip);

                            items.Add(new UIContextMenuItem("LAN: " + intf.Name, () =>
                            {
                                DiscordRpcEngine.SetArchiveAddress(fullIp, "(LAN joinable)");
                                UIAlert.Alert(GetString("110"), GetString("111"), true);

                                UpdateDiscordButtonState();
                            }));
                        }
                    }
                }

                _ = new UIContextMenu(button, items, this);
            }
            else
            {
                var ip = FindController<CoreGameScreenController>().ArchiveHost.CityAddress;

                DiscordRpcEngine.SetArchiveAddress(ip, "(shared joinable)");
                UIAlert.Alert(GetString("110"), GetString("111"), true);

                UpdateDiscordButtonState();
            }
        }

        public override void Update(UpdateState state)
        {
            PositionDialog();

            base.Update(state);
        }

        private ArchiveServerType GetServerType(CoreGameScreenController controller)
        {
            if (controller == null || controller.Mode != Regulators.CityConnectionMode.ARCHIVE || controller.ArchiveConfig.HasFlag(Common.ArchiveConfigFlags.Offline))
            {
                return ArchiveServerType.Offline;
            }

            if (controller.ArchiveHost.ConnectType == ConnectArchiveType.SelfHost)
            {
                return ArchiveServerType.ThisClient;
            }

            if (controller.ArchiveConfig.HasFlag(Common.ArchiveConfigFlags.DedicatedServer))
            {
                return ArchiveServerType.Dedicated;
            }

            return ArchiveServerType.OtherClient;
        }

        private void PositionDialog()
        {
            var screenWidth = GameFacade.Screens.CurrentUIScreen.ScreenWidth;

            var pos = new Vector2(MathF.Round((screenWidth - Size.X) / 2), 24);

            if (Position != pos)
            {
                Position = pos;
            }
        }

        public void ShowIPs(UIElement element)
        {
            var vbox = Container;
            vbox.Remove(ShowIPButton);

            vbox.Add(new UILabel()
            {
                Caption = GetString("26"), // Public IP:
                CaptionStyle = TitleStyle,
            });

            var hbox = new UIHBoxContainer();
            hbox.Add(PublicIPLabel = new UILabel()
            {
                Caption = GetString("27") // fetching
            });
            hbox.AutoSize();

            PublicIPContainer = hbox;

            vbox.Add(hbox);

            if (ServerType == ArchiveServerType.ThisClient)
            {
                DetermineMyPublicIp();

                vbox.Add(new UISpacer(1, 8));

                // Display private IPs too
                vbox.Add(new UILabel()
                {
                    Caption = GetString("28"), // Private IPs:
                    CaptionStyle = TitleStyle,
                });

                NetworkInterface[] network = NetworkInterface.GetAllNetworkInterfaces();

                foreach (NetworkInterface intf in network)
                {
                    var props = intf.GetIPProperties();
                    foreach (var unicast in props.UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        {
                            var ip = unicast.Address.ToString();

                            if (ip == "127.0.0.1")
                            {
                                // Not really useful to know the loopback.
                                continue;
                            }

                            hbox = new UIHBoxContainer();
                            hbox.Add(new UILabel()
                            {
                                Caption = $"{intf.Name}:",
                                CaptionStyle = InterfaceStyle
                            });
                            hbox.Add(new UILabel()
                            {
                                Caption = AddPort(ip)
                            });

                            AddCopyButton(hbox, AddPort(ip));

                            vbox.Add(hbox);
                        }
                    }
                }
            }
            else
            {
                var ip = FindController<CoreGameScreenController>().ArchiveHost.CityAddress;

                PublicIPLabel.Caption = ip;
                PublicIPLabel.Size = default;
                PublicIPLabel.AutoSize();
                AddCopyButton(PublicIPContainer, ip);
                RecalculateSize();
            }

            RecalculateSize();
        }

        private void AddCopyButton(UIHBoxContainer container, string copyString)
        {
            if (container.GetChildren().Any(x => x is UIButton))
            {
                // Already has the copy button...
                return;
            }

            var btn = new UIButton()
            {
                Texture = CopyButtonTexture,
                Caption = GetString("33"), // Copy
                CaptionStyle = CopyStyle,
                Disabled = !ClipboardHandler.Default.Supported
            };

            btn.OnButtonClick += (elem) =>
            {
                ClipboardHandler.Default.Set(copyString);
                UIScreen.GlobalShowAlert(new UIAlertOptions()
                {
                    Message = GetString("34"), // Copied to clipboard
                }, true);
            };

            container.Add(btn);

            container.AutoSize();
        }

        private void RecalculateSize()
        {
            var vbox = Container;

            vbox.AutoSize();

            if (ShowIPButton != null)
            {
                var showIPBase = vbox.Position + ShowIPButton.Position;

                DiscordButton.Position = new Vector2(vbox.Size.X - 22, showIPBase.Y + 4);
            }
            else
            {
                DiscordButton.Visible = false;
            }

            SetSize((int)vbox.Size.X + 40, (int)vbox.Size.Y + 70);
            PositionDialog();
        }

        private string AddPort(string ip)
        {
            // When the port is different from the default,
            // append it to the IP.
            return Port == ":33101" ? ip : (ip + Port);
        }

        private Task<string> DetermineMyPublicIp()
        {
            return Task.Run(() =>
            {
                WebClient webClient = new WebClient();

                string result;
                try
                {
                    result = webClient.DownloadString("https://api.ipify.org");
                }
                catch
                {
                    result = null;
                }

                if (result != null && !IPAddress.TryParse(result, out IPAddress addr))
                {
                    result = null;
                }

                GameThread.InUpdate(() =>
                {
                    if (PublicIPLabel != null)
                    {
                        if (result == null)
                        {
                            PublicIPLabel.Caption = GetString("35");
                        }
                        else
                        {
                            PublicIPLabel.Caption = AddPort(result);
                            PublicIPLabel.Size = default;
                            PublicIPLabel.AutoSize();
                            AddCopyButton(PublicIPContainer, AddPort(result));
                            RecalculateSize();
                        }
                    }
                });

                return result;
            });
        }
    }
}
