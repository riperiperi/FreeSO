using System;
using FSO.Client.UI.Framework;
using FSO.Client.UI.Controls;
using Microsoft.Xna.Framework;
using FSO.Client.UI.Archive;
using FSO.Client.Controllers;
using System.Diagnostics.CodeAnalysis;

namespace FSO.Client.UI.Panels
{
    //in matchmaker displays title of city. in lot displays lot name.
    public struct GameTitle(string title, uint lotId = 0) : IEquatable<GameTitle>
    {
        public string Title = title;
        public uint LotID = lotId;

        public readonly bool Equals(GameTitle other) => Title == other.Title && LotID == other.LotID;

        public override readonly bool Equals([NotNullWhen(true)] object obj)
        {
            return obj is GameTitle title && Equals(title);
        }

        public override readonly int GetHashCode()
        {
            return HashCode.Combine(Title, LotID);
        }

        public static bool operator ==(GameTitle left, GameTitle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(GameTitle left, GameTitle right)
        {
            return !(left == right);
        }
    }

    public class UIGameTitle : UICachedContainer
    {
        public UIImage Background;
        public UILabel Label;
        public UIButton CancelButton;
        public UIButton InfoButton;

        public GameTitle Title { get; private set; }
        private Tuple<string, Action> OverrideMode;
        private bool ShowInfo;
        private bool InfoOpen;

        public UIGameTitle()
        {
            Background = new UIImage(GetTexture((ulong)0x000001A700000002));
            Background.With9Slice(40, 40, 0, 0);
            this.AddAt(0, Background);
            Background.BlockInput();

            Label = new UILabel();
            Label.CaptionStyle = TextStyle.DefaultLabel.Clone();
            Label.CaptionStyle.Size = 11;
            Label.Alignment = TextAlignment.Middle;
            this.Add(Label);

            var ui = Content.Content.Get().CustomUI;
            var btnTex = ui.Get("chat_cat.png").Get(GameFacade.GraphicsDevice);

            var btnCaption = TextStyle.DefaultLabel.Clone();
            btnCaption.Size = 8;
            btnCaption.Shadow = true;

            CancelButton = new UIButton(btnTex);
            CancelButton.Caption = GameFacade.Strings.GetString("f115", "48");
            CancelButton.CaptionStyle = btnCaption;
            CancelButton.OnButtonClick += CancelOverride;
            CancelButton.Width = 64;
            CancelButton.Y = 2;
            Add(CancelButton);

            InfoButton = new UIButton(btnTex)
            {
                Caption = "i",
                CaptionStyle = btnCaption,
                Tooltip = GameFacade.Strings.GetString("f128", "19"),
                Width = 20,
                Y = 2,
                Visible = false
            };
            InfoButton.OnButtonClick += ShowInfoPressed;
            Add(InfoButton);

            SetTitle(new GameTitle("Not Blazing Falls"));
        }

        private void ShowInfoPressed(UIElement button)
        {
            if (Title.LotID != 0)
            {
                ShowLotInfo();
            }
            else
            {
                ShowServerInfo();
            }
        }

        private void ShowLotInfo()
        {
            var controller = GameFacade.Screens.CurrentUIScreen.FindController<CoreGameScreenController>();
            if (controller != null)
            {
                controller.ShowLotPage(Title.LotID);
                return;
            }
        }

        private void ShowServerInfo()
        {
            if (!InfoOpen)
            {
                InfoOpen = true;
                var info = new UIArchiveHostInformation(FindController<CoreGameScreenController>());
                info.CloseButton.OnButtonClick += (elem) =>
                {
                    InfoOpen = false;
                    UIScreen.RemoveDialog(info);
                };

                UIScreen.ShowDialog(info, false);
            }
        }

        private void CancelOverride(UIElement button)
        {
            OverrideMode?.Item2?.Invoke();
        }

        public void SetOverrideMode(string title, Action callback)
        {
            Label.Caption = title;

            var style = Label.CaptionStyle;

            var twidth = style.MeasureString(title).X;
            var ScreenWidth = GlobalSettings.Default.GraphicsWidth / 2;

            var width = twidth + 72;

            X = ScreenWidth - (width / 2 + 40);
            Background.X = 0;
            Background.SetSize(width + 80, 24);
            Size = new Vector2(width + 80, 24);

            Label.X = 40;
            Label.Size = new Vector2(width, 20);

            //cancel button

            CancelButton.Visible = true;
            CancelButton.X = twidth + 48;
            CancelButton.Y = 2;
            CancelButton.Width = 64;

            InfoButton.Visible = false;

            OverrideMode = new Tuple<string, Action>(title, callback);
        }

        public void ClearOverrideMode()
        {
            OverrideMode = null;
            SetNormalTitle(Title);
        }

        public void SetTitle(GameTitle title)
        {
            var controller = FindController<CoreGameScreenController>();
            ShowInfo = controller?.Mode == Regulators.CityConnectionMode.ARCHIVE || (title.LotID != 0 && controller != null);
            Title = title;

            if (OverrideMode == null) SetNormalTitle(Title);
        }

        private void SetNormalTitle(GameTitle title)
        {
            Label.Caption = title.Title;

            var style = Label.CaptionStyle;

            var twidth = style.MeasureString(title.Title).X;
            var ScreenWidth = GlobalSettings.Default.GraphicsWidth/2;

            var width = ShowInfo ? twidth + 28 : twidth;

            X = ScreenWidth - (width / 2 + 40);
            Background.X = 0;
            Background.SetSize(width + 80, 24);
            Size = new Vector2(width + 80, 24);

            Label.X = 40;
            Label.Size = new Vector2(width, 20);

            InfoButton.Visible = ShowInfo;
            if (ShowInfo)
            {
                InfoButton.X = twidth + 48;
                InfoButton.Tooltip = title.LotID == 0 ? GameFacade.Strings.GetString("f128", "19") : GameFacade.Strings.GetString("f128", "348");
            }

            CancelButton.Visible = false;
        }
    }
}
