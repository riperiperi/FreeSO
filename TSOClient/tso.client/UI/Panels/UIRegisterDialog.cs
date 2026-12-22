using System;
using System.Net.Mail;
using System.Text.RegularExpressions;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Server.Clients;
using Microsoft.Xna.Framework;

namespace FSO.Client.UI.Panels
{
    /// <summary>
    /// Allows the user to create an account on the server they are about to log in to.
    /// </summary>
    public class UIRegisterDialog : UIDialog
    {
        private const int FieldWidth = 310;
        private const int FieldSpacing = 56;

        /// <summary>
        /// Should match the validation performed by the server's RegistrationController.
        /// </summary>
        private static readonly Regex UsernameValidation = new Regex("^[a-z0-9][a-z0-9_]{2,23}$");

        private static readonly Color StatusColor = Color.White;
        private static readonly Color ErrorColor = new Color(255, 122, 77);

        private readonly UITextEdit UsernameInput;
        private readonly UITextEdit EmailInput;
        private readonly UITextEdit PasswordInput;
        private readonly UITextEdit ConfirmInput;
        private readonly UITextEdit KeyInput;
        private readonly UILabel StatusLabel;
        private readonly UIButton RegisterButton;
        private readonly UIButton CancelButton;

        private readonly ApiClient Api;
        private readonly Action<string> OnRegistered;
        private bool Busy;

        private string Username => UsernameInput.CurrentText.Trim().ToLowerInvariant();
        private string Email => EmailInput.CurrentText.Trim();
        private string Password => PasswordInput.CurrentText;
        private string Key => KeyInput.CurrentText.Trim();

        /// <param name="serverUrl">Base url of the server to register on.</param>
        /// <param name="onRegistered">Called with the new username when an account has been created.</param>
        public UIRegisterDialog(string serverUrl, Action<string> onRegistered)
            : base(UIDialogStyle.Standard, true)
        {
            Api = new ApiClient(serverUrl);
            OnRegistered = onRegistered;

            Caption = GetString("2");
            Opacity = 0.9f;
            SetSize(350, 432);

            UsernameInput = AddField(0, "3", 24);
            EmailInput = AddField(1, "4", 120); //size of the email column on the server
            PasswordInput = AddField(2, "5", 64); //same limit as the login dialog
            PasswordInput.Password = true;
            ConfirmInput = AddField(3, "6", 64);
            ConfirmInput.Password = true;
            KeyInput = AddField(4, "7", 255);

            StatusLabel = new UILabel
            {
                X = 20,
                Y = 330,
                Size = new Vector2(FieldWidth, 40),
                Wrapped = true,
                Caption = ""
            };
            Add(StatusLabel);

            RegisterButton = new UIButton
            {
                X = 116,
                Y = 378,
                Width = 100,
                Caption = GetString("1")
            };
            RegisterButton.OnButtonClick += Submit;
            Add(RegisterButton);

            CancelButton = new UIButton
            {
                X = 226,
                Y = 378,
                Width = 100,
                Caption = GetString("8")
            };
            CancelButton.OnButtonClick += Cancel;
            Add(CancelButton);
        }

        private static string GetString(string id, params string[] args)
        {
            return GameFacade.Strings.GetString("f134", id, args);
        }

        private UITextEdit AddField(int index, string labelID, int maxChars)
        {
            var y = 50 + index * FieldSpacing;

            Add(new UILabel
            {
                Caption = GetString(labelID),
                X = 24,
                Y = y
            });

            var input = UITextEdit.CreateTextBox();
            input.X = 20;
            input.Y = y + 22;
            input.MaxChars = maxChars;
            input.SetSize(FieldWidth, 27);
            input.OnEnterPress += Submit;
            Add(input);

            return input;
        }

        private void Submit(UIElement element)
        {
            if (Busy) return;

            var error = Validate();
            if (error != null)
            {
                ShowError(error);
                return;
            }

            SetBusy();
            _ = Api.Register(Username, Email, Password, Key, RegisterComplete);
        }

        /// <summary>
        /// Performs the checks that don't need the server. Returns the error code, or null if everything is valid.
        /// </summary>
        private string Validate()
        {
            if (Username.Length < 3) return "user_short";
            if (Username.Length > 24) return "user_long";
            if (!UsernameValidation.IsMatch(Username)) return "user_invalid";
            if (!MailAddress.TryCreate(Email, out _)) return "email_invalid";
            if (Password.Length == 0) return "pass_required";
            if (Password != ConfirmInput.CurrentText) return "pass_mismatch";
            return null;
        }

        private void RegisterComplete(ApiRegistrationResult result)
        {
            if (result.Error == "missing_confirmation_token")
            {
                //this server wants us to verify our email address first.
                //%token% within the "confirmation url" is replaced with the code when the server sends the email.
                _ = Api.RequestRegistrationToken(Email, GetString("15"), TokenRequestComplete);
                return;
            }

            Complete(result);
        }

        private void TokenRequestComplete(ApiRegistrationResult result)
        {
            if (!result.Success && result.Error != "confirmation_pending")
            {
                ShowError(result.Error);
                return;
            }

            UIAlert.Prompt(GetString("12"), GetString(result.Success ? "13" : "14", Email), true, (token) =>
            {
                if (string.IsNullOrWhiteSpace(token))
                {
                    SetIdle("", StatusColor);
                    return;
                }

                _ = Api.RegisterWithToken(Username, Password, Key, token.Trim(), Complete);
            });
        }

        private void Complete(ApiRegistrationResult result)
        {
            if (!result.Success)
            {
                ShowError(result.Error);
                return;
            }

            var username = Username;
            Close();

            UIAlert alert = null;
            alert = UIScreen.GlobalShowAlert(new UIAlertOptions
            {
                Title = GetString("10"),
                Message = GetString("11", username),
                Buttons = UIAlertButton.Ok((btn) =>
                {
                    UIScreen.RemoveDialog(alert);
                    OnRegistered(username);
                })
            }, true);
        }

        private void SetBusy()
        {
            Busy = true;
            RegisterButton.Disabled = true;
            CancelButton.Disabled = true;
            SetStatus(GetString("9"), StatusColor);
        }

        private void SetIdle(string status, Color color)
        {
            Busy = false;
            RegisterButton.Disabled = false;
            CancelButton.Disabled = false;
            SetStatus(status, color);
        }

        private void ShowError(string error)
        {
            SetIdle(GetErrorMessage(error), ErrorColor);
        }

        private void SetStatus(string text, Color color)
        {
            StatusLabel.NewStyle(color, 9);
            StatusLabel.Caption = text;
        }

        private static string GetErrorMessage(string error)
        {
            switch (error)
            {
                case "user_short": return GetString("20");
                case "user_long": return GetString("21");
                case "user_invalid": return GetString("22");
                case "pass_required": return GetString("23");
                case "pass_mismatch": return GetString("24");
                case "email_invalid": return GetString("25");
                case "key_wrong": return GetString("26");
                case "ip_banned": return GetString("27");
                case "registrations_too_frequent": return GetString("28");
                case "user_exists": return GetString("29");
                case "email_taken": return GetString("30");
                case "invalid_token": return GetString("31");
                case "email_failed": return GetString("32");
                case ApiRegistrationResult.ConnectionFailed: return GetString("33");
                default: return GetString("34", error);
            }
        }

        private void Cancel(UIElement button)
        {
            Close();
        }

        private void Close()
        {
            UIScreen.RemoveDialog(this);
            Api.Dispose();
        }
    }
}
