using FSO.Client.Controllers;
using FSO.Client.Controllers.Panels;
using FSO.Client.GameContent;
using FSO.Client.Network;
using FSO.Client.Regulators;
using FSO.Client.UI;
using FSO.Client.UI.Archive;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Client.UI.Panels;
using FSO.Client.UI.Screens;
using FSO.Client.Utils;
using FSO.Common;
using FSO.Common.DatabaseService.Model;
using FSO.Common.DataService.Model;
using FSO.Common.Serialization.Primitives;
using FSO.Common.Utils;
using FSO.Common.Utils.Interop;
using FSO.Server.Clients;
using FSO.Server.Embedded;
using FSO.Server.Protocol.CitySelector;
using FSO.Server.Protocol.Electron.Packets;
using FSO.Server.Protocol.Voltron.Packets;
using FSO.UI.Model;
using MSDFData;
using Ninject;
using System.Collections.Immutable;

namespace FSO.Client
{
    /// <summary>
    /// Handles the game flow between various game modes, e.g. login => city view
    /// </summary>
    public class GameController
    {
        private object CurrentController;
        private UIScreen CurrentView;
        private IKernel Kernel;
        private static bool DummyLinker;

        private EmbeddedServer Server;
        private UIDialog ShutdownDialog;
        private uint? ArchiveLotId;

        private UIAlert FatalAlert;
        private int FatalAlertPriority;

        public GameController(IKernel kernel)
        {
            this.Kernel = kernel;
            if (DummyLinker) LinkEveryController();
        }

        public void DebugShowTypeFaceScreen()
        {
            var screen = new DebugTypeFaceScreen();

            /** Remove preload screen **/
            GameFacade.Screens.AddScreen(screen);
        }

        /// <summary>
        /// Start the preloading process
        /// </summary>
        public void StartLoading()
        {
            ChangeState<LoadingScreen, LoadingScreenController>((view, controller) =>
            {
                controller.Preload();
            });
        }

        public void Start()
        {
            var version = Content.Content.Get().VersionString;
            NativeWindow.RegisterDragCallback(GameFacade.Game.Window.Handle, DragDrop);
            if (FSOEnvironment.MissingTSO)
            {
                TsoInstaller();
            }
            else
            {
                if (version == "1.1097.1.0") StartLoading();
                else WrongVersion();
            }
        }

        /// <summary>
        /// Shows up before login if the current TSO version is incorrect. Allows patching of known TSO versions.
        /// </summary>
        public void WrongVersion()
        {
            var screen = Kernel.Get<TSOVersionPatchScreen>();
            GameFacade.Screens.RemoveCurrent();
            GameFacade.Screens.AddScreen(screen);
        }

        /// <summary>
        /// Shows up if The Sims Online isn't detected, allows the user to download and extract the game files.
        /// </summary>
        public void TsoInstaller()
        {
            var screen = Kernel.Get<TSOInstallScreen>();
            GameFacade.Screens.RemoveCurrent();
            GameFacade.Screens.AddScreen(screen);
        }

        private void UpdaterCleanup()
        {
            try
            {
                if (File.Exists("updateError.txt"))
                {
                    UIAlert.Alert(GameFacade.Strings.GetString("f101", "30"), File.ReadAllText("updateError.txt"), true);
                    File.Delete("updateError.txt");
                }
            }
            catch (Exception)
            {
                //maybe signal to user that the updater update failed
            }

            try
            {
                if (File.Exists("update2.exe"))
                {
                    File.Delete("update.exe");
                    File.Move("update2.exe", "update.exe");
                }

                if (File.Exists("update2"))
                {
                    File.Delete("update");
                    File.Move("update2", "update");
                }
            }
            catch (Exception)
            {
                //maybe signal to user that the updater update failed
            }
        }

        /// <summary>
        /// Show the login screen
        /// </summary>
        public void ShowLogin()
        {
            InitializeArchive();
            UpdaterCleanup();
        }

        public void ShowServerLogin()
        {
            ChangeState<LoginScreen, LoginController>((view, controller) =>
            {
                DiscordRpcEngine.SendFSOPresence("In Main Menu");
            });
        }

        public void ShowServerLogin(string url)
        {
            GlobalSettings.Default.GameEntryUrl = url;
            GlobalSettings.Default.CitySelectorUrl = url;
            GlobalSettings.Default.Save();

            var kernel = FSOFacade.Kernel;
            kernel.Get<AuthClient>().SetBaseUrl(url);
            kernel.Get<CityClient>().SetBaseUrl(url);

            ShowServerLogin();
        }

        /// <summary>
        /// Go to the person selection page
        /// </summary>
        public void ShowPersonSelection()
        {
            if (GlobalSettings.Default.CompatState == -1)
            {
                GlobalSettings.Default.CompatState = 0;
                GlobalSettings.Default.Save();
            }
            ChangeState<PersonSelection, PersonSelectionController>((view, controller) =>
            {

                DiscordRpcEngine.SendFSOPresence("In Select A Sim");
            });
        }

        public void ShowPersonCreation(ShardStatusItem selectedCity)
        {
            var screen = Kernel.Get<PersonSelectionEdit>();
            //screen.SelectedCity = selectedCity;
            GameFacade.Screens.RemoveCurrent();
            GameFacade.Screens.AddScreen(screen);
        }

        public void LinkEveryController()
        {
            //obvious question - "why":
            //this is for mono ahead of time compilation. By referencing everything here,
            //we make sure these classes and generic variants are AOT compiled

            var load = new LoadingScreen();
            var loadc = new LoadingScreenController(null, null, null);

            
            var screen = new PersonSelectionEdit();
            var t = new TerrainController(null, null, null, null, null);
            var n = new Network.Network(null, null, null, null);
            var v = new Credits();
            var cd = new Common.DataService.ClientDataService(null, null, null);
            var c = new CoreGameScreen();
            var cc = new CoreGameScreenController(null, null, null, null, null);
            var s = new SandboxGameScreen();
            var ps = new PersonSelection(null, null);
            var psc = new PersonSelectionController(null, null, null, null);
            var cl1 = new Server.Clients.AuthClient("");
            var cl2 = new Server.Clients.CityClient("");
            var cl3 = new Server.Clients.ApiClient("");
            var ls = new LoginScreen(null);
            var lc = new LoginController(null, null);
            var lr = new Regulators.LoginRegulator(null, null, null);

            var seled = new PersonSelectionEditController(null, null);
            var casr = new Regulators.CreateASimRegulator(null);
            var purch = new Regulators.PurchaseLotRegulator(null);
            var conn = new Regulators.LotConnectionRegulator(null, null, null);
            var t2 = new Regulators.CityConnectionRegulator(null, null, null, null, Kernel, null, null);
            var neigh = new Regulators.GenericActionRegulator<NhoodRequest, NhoodResponse>(null);
            var bulletin = new Regulators.GenericActionRegulator<BulletinRequest, BulletinResponse>(null);
            var regu = new Regulators.RegulatorsModule();

            var prov = new CacheProvider();
            var clip = new AuthClientProvider(null);
            var citp = new CityClientProvider(null);
            var ar = new Server.Clients.AriesClient(null);
            var tso = new cTSOSerializerProvider(null);
            var ser = new Server.Protocol.Voltron.DataService.cTSOSerializer(null);
            var mods = new ModelSerializerProvider(null);
            var dbs = new Common.DatabaseService.DatabaseService(null);
            var cds = new Common.DataService.ClientDataService(null, null, null);

            var arp = new Server.Protocol.Aries.AriesProtocolDecoder(null);
            var are = new Server.Protocol.Aries.AriesProtocolEncoder(null);
            var serc = new Common.Serialization.SerializationContext(null, null);

            var ff = new FieldFont();
            var fa = new FieldAtlas();
            var fg = new FieldGlyph();
            var kp = new KerningPair();
            var met = new Metrics();
            var dict = new Dictionary<char, FieldGlyph>();

            var packets = new object[]
            {
                new ClientOnlinePDU(),
                new HostOnlinePDU(),
                new SetIgnoreListPDU(),
                new SetIgnoreListResponsePDU(),
                new SetInvinciblePDU(),
                new RSGZWrapperPDU(),
                new TransmitCreateAvatarNotificationPDU(),
                new DataServiceWrapperPDU(),
                new DBRequestWrapperPDU(),
                new OccupantArrivedPDU(),
                new ClientByePDU(),
                new ServerByePDU(),
                new FindPlayerPDU(),
                new FindPlayerResponsePDU(),
                new ChatMsgPDU(),
                new AnnouncementMsgPDU(),

                new MessagingWindowController(null, null, null),
                new Controllers.Panels.SecureTradeController(null,null),
                new GizmoSearchController(null, null, null),
                new GizmoTop100Controller(null, null, null, null, null),
                new LotAdmitController(null, null, null),
                new GizmoController(null, null, null),
                new PersonPageController(null,null,null),
                new LotPageController(null, null, null),
                new BookmarksController(null, null, null),
                new RelationshipDialogController(null, null, null, null),
                new InboxController(null, null, null, null),
                new JoinLotProgressController(null, null),
                new DisconnectController(null, null, null, null, null),
                new GenericSearchController(null, null),
                new NeighPageController(null, null, null),
                new RatingListController(null, null, null),
                new RatingSummaryController(null, null, null),
                new NeighborhoodActionController(null),

                ImmutableList.Create<uint>(),
                ImmutableList.Create<JobLevel>(),
                ImmutableList.Create<Relationship>(),
                ImmutableList.Create<Bookmark>(),
                ImmutableList.Create<bool>(),
                
                new cTSOGenericData(),
            };
        }

        public void InitializeArchive()
        {
            ChangeState<TransitionScreenWithUpdate, ConnectArchiveController>((view, controller) =>
            {
                controller.Initialize();
                DiscordRpcEngine.SendFSOPresence("In Archive Mode");
            });
        }


        public void ConnectToCity(string cityName, uint avatarId, uint? lotId)
        {
            ChangeState<TransitionScreen, ConnectCityController>((view, controller) =>
            {
                controller.Connect(cityName, avatarId, () => { GotoCity(controller.AvatarData, lotId); }, new Common.Utils.Callback(Disconnect));
            });
        }

        public void SetArchiveLot(uint lotId)
        {
            ArchiveLotId = lotId == 0 ? null : lotId;
        }

        public void ConnectToArchive(string displayName, string address, ConnectArchiveType connectType)
        {
            ArchiveLotId = null;
            var controller = CurrentController as ConnectArchiveController;
            controller.Connect(displayName, address, connectType, () => { GotoCity(controller.AvatarData, ArchiveLotId); }, new Common.Utils.Callback(Disconnect));
        }

        public void RetireAvatar(string cityName, uint avatarId)
        {
            ChangeState<TransitionScreen, ConnectCityController>((view, controller) =>
            {
                controller.Connect(cityName, avatarId, () => {
                    var network = Kernel.Get<Network.Network>();
                    network.CityClient.Write(new AvatarRetireRequest());
                    GameThread.SetTimeout(() =>
                    {
                        Disconnect();
                    }, 1000);
                }, new Common.Utils.Callback(Disconnect));
            });
        }

        public void ConnectToCAS(string cityName)
        {
            /**
             * Steps:
             *  1) Show transition screen and open a connectino to the server
             *  2) If connection succeeds, go to CAS
             *  3) If connection fails, go back to SAS
             */
            ChangeState<TransitionScreen, ConnectCASController>((view, controller) =>
            {
                controller.Connect(cityName, new Common.Utils.Callback(() => GotoCAS()), new Common.Utils.Callback(Disconnect));
            });
        }

        public void SelectFromCASArchive(uint avatarId)
        {
            // Change back to the archive transition screen and choose the new character.
            ChangeState<TransitionScreen, ConnectArchiveController>((view, controller) =>
            {
                controller.SetCallbacks(() => { GotoCity(controller.AvatarData, null); }, new Common.Utils.Callback(Disconnect));
                controller.SelectAvatar(avatarId);
            });
        }

        public void ReturnToSASArchive()
        {
            // Change back to the archive transition screen and reconnect.
            ChangeState<TransitionScreen, ConnectArchiveController>((view, controller) =>
            {
                controller.ReturnToSAS(() => { GotoCity(controller.AvatarData, ArchiveLotId); }, new Common.Utils.Callback(Disconnect));
            });
        }

        public void GotoCAS(bool archive = false){
            ChangeState<PersonSelectionEdit, PersonSelectionEditController>((view, controller) => {
                controller.Archive = archive;
            });
        }

        public void GotoCity(LoadAvatarByIDResponse dbAvatar, uint? lotId)
        {
            ChangeState<CoreGameScreen, CoreGameScreenController>((view, controller) =>{
                view.VisualBudget = dbAvatar.Cash;

                if(dbAvatar.Bonus != null && dbAvatar.Bonus.Count > 0)
                {
                    UIScreen.ShowDialog(new UIBonusDialog(dbAvatar.Bonus), true);
                }

                if (lotId.HasValue){
                    controller.JoinLot(lotId.Value);
                }
            });
        }

        private bool InCity => CurrentController is CoreGameScreenController ||
            CurrentController is ConnectCASController ||
            CurrentController is ConnectCityController ||
            CurrentController is PersonSelectionEditController;

        public void Disconnect()
        {
            Disconnect(!InCity);
        }

        public void Disconnect(bool toLogin)
        {
            DiscordRpcEngine.Secret = null;
            FatalAlertPriority = 0;
            ChangeState<TransitionScreen, DisconnectController>((view, controller) =>
            {
                controller.Disconnect((forceLogin) => HandleDisconnect(forceLogin || toLogin), toLogin);
            });
        }


        private void HandleDisconnect(bool forceLogin){
            //Depending on how long is left on the session take user
            //to SAS or login screen
            if (forceLogin)
                ShowLogin();
            else
                ShowPersonSelection();
        }

        public void FatalNetworkError(int code)
        {
            var title = GameFacade.Strings.GetString("222", "1");
            var desc = GameFacade.Strings.GetString("222", "2").Replace("%d", code.ToString());
            FatalError(title, desc);
        }

        public void FatalErrorMessage(AnnouncementMsgPDU pdu)
        {
            var sender = pdu.SenderID.Length > 2 ? pdu.SenderID.Substring(2) : "";

            if (sender.StartsWith("cst:"))
            {
                var cstId = sender.Substring(4);
                if (int.TryParse(cstId, out int cstNum)) {

                    var title = GameFacade.Strings.GetString("f128", cstNum.ToString());
                    var desc = GameFacade.Strings.GetString("f128", (cstNum + 1).ToString());
                    FatalError(title, desc, 1);
                    return;
                }
            }
            else
            {
                FatalError(pdu.Subject, pdu.Message, 1);
            }
        }

        /// <summary>
        /// When something goes very wrong, e.g. the server connection drops
        /// This method should be used. The game controller will tell the user
        /// and then work to clean everything up
        /// </summary>
        public void FatalError(string errorTitle, string errorMessage, int alertPriority = 0){
            if (ShutdownDialog != null)
            {
                // If the game is shutting down, don't show any errors.
                return;
            }

            if (alertPriority < FatalAlertPriority && FatalAlert?.Parent == UIScreen.Current)
            {
                return;
            }

            if (FatalAlert != null)
            {
                UIScreen.RemoveDialog(FatalAlert);
            }

            FatalAlertPriority = alertPriority;
            FatalAlert = UIScreen.GlobalShowAlert(new UI.Controls.UIAlertOptions {
                Message = errorMessage,
                Title = errorTitle,
                Buttons = UIAlertButton.Ok(x => Disconnect())
            }, true);
        }

        private UIDebugMenu _DebugMenu;
        private bool _DebugVisible = false;
        private DialogReference _DebugDialog;

        public void ToggleDebugMenu()
        {
            if(_DebugMenu == null){
                _DebugMenu = new UIDebugMenu();
                _DebugDialog = new UI.DialogReference()
                {
                    Dialog = _DebugMenu,
                    Modal = true
                };
            }

            if (_DebugVisible){
                _DebugVisible = false;
                GameFacade.Screens.AddDialog(_DebugDialog);
            }else{
                _DebugVisible = true;
                GameFacade.Screens.RemoveDialog(_DebugDialog);
            }
        }

        private void ChangeState<TView, TController>(Callback<TView, TController> onCreated) where TView : UIScreen
        {
            Binding.DisposeAll();
            GameThread.InUpdate(() =>
            {
                GameFacade.Cursor.SetCursor(Common.Rendering.Framework.CursorType.Normal); //reset cursor
                if (CurrentController != null)
                {
                    if (CurrentController is IDisposable)
                    {
                        ((IDisposable)CurrentController).Dispose();
                    }
                }

                var view = (UIScreen)Kernel.Get<TView>();
                var controller = ControllerUtils.BindController<TController>(view);
                GameFacade.Screens.RemoveCurrent();
                GameFacade.Screens.AddScreen(view);

                CurrentController = controller;
                CurrentView = view;

                onCreated((TView)view, controller);
            });
        }

        private void ChangeState<TView>(Callback<TView> onCreated) where TView : UIScreen
        {
            Binding.DisposeAll();
            GameThread.InUpdate(() =>
            {
                GameFacade.Cursor.SetCursor(Common.Rendering.Framework.CursorType.Normal); //reset cursor
                if (CurrentController != null)
                {
                    if (CurrentController is IDisposable)
                    {
                        ((IDisposable)CurrentController).Dispose();
                    }
                }

                var view = (UIScreen)Kernel.Get<TView>();
                GameFacade.Screens.RemoveCurrent();
                GameFacade.Screens.AddScreen(view);

                CurrentController = null;
                CurrentView = view;

                onCreated((TView)view);
            });
        }

        public void EnterSandboxMode(string lotName, bool external)
        {
            ChangeState<SandboxGameScreen, SandboxGameScreenController>((screen, controller) =>
            {
                screen.Initialize(lotName, external);
                DiscordRpcEngine.SendFSOPresence("Playing Sandbox Mode");
            });
        }

        public void ShowCredits()
        {
            var screen = Kernel.Get<Credits>();
            UIScreen.GlobalShowDialog(screen, true);
        }

        public void RegisterServer(EmbeddedServer server)
        {
            Server = server;
        }

        public bool CloseAttempt()
        {
            if (Server != null)
            {
                if (ShutdownDialog == null)
                {
                    ShutdownDialog = new UIArchiveServerStatusDialog(false, Server, null);

                    UIScreen.GlobalShowDialog(ShutdownDialog, true);
                }
                else
                {
                    // Clicked close more than once. (forcibly close the game)
                    Environment.Exit(0);
                    return true;
                }

                return false;
            }

            return true;
        }

        public bool HasServer()
        {
            return Server != null;
        }

        public void CloseServer(Action callback)
        {
            if (Server != null)
            {
                if (ShutdownDialog == null)
                {
                    ShutdownDialog = new UIArchiveServerStatusDialog(false, Server, () => {
                        UIScreen.RemoveDialog(ShutdownDialog);
                        ShutdownDialog = null;
                        Server = null; 
                        callback();
                    });

                    UIScreen.GlobalShowDialog(ShutdownDialog, true);

                    return;
                }
            }

            callback();
        }

        public ArchiveConfiguration GetServerConfig()
        {
            return Server?.Config;
        }

        public void StartDebugTools()
        {
			/*
            if (GameFacade.DebugWindow != null)
            {
                if (GameFacade.DebugWindow.Visible)
                {
                    GameFacade.DebugWindow.Hide();
                }
                else
                {
                    GameFacade.DebugWindow.Show();
                }
                return;
            }

            var debugWindow = new FSO.Client.Debug.TSOClientTools();
            GameFacade.DebugWindow = debugWindow;

            debugWindow.Show();
			*/
            //debugWindow.PositionAroundGame(GameFacade.Game.Window);
        }

        private void DragDrop(string path)
        {
            var current = UIScreen.Current;
            if (current is SandboxGameScreen || current is LoginScreen)
            {
                if (UIScreen.Current is SandboxGameScreen)
                {
                    var sand = (SandboxGameScreen)UIScreen.Current;
                    sand.Initialize(path, false);
                }
                else
                {
                    FSOFacade.Controller.EnterSandboxMode(path, false);
                }
            }
        }
    }

}
