using System;
using OneSignalDemo.Services;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI.Dialogs
{
    public class LoginDialog : DialogBase
    {
        private readonly Action<string, string> _onConfirm;
        private readonly bool _isSwitchUser;
        private TextField _externalIdField;
        private TextField _jwtField;
        private Button _confirmButton;

        public LoginDialog(Action<string, string> onConfirm, bool isSwitchUser = false)
        {
            _onConfirm = onConfirm;
            _isSwitchUser = isSwitchUser;
        }

        protected override void BuildContent(VisualElement container)
        {
            var title = new Label("Login User");
            title.AddToClassList("dialog-title");
            title.AddToClassList("text-dialog-title");
            container.Add(title);

            var label = new Label("External User Id");
            label.AddToClassList("input-label");
            label.AddToClassList("text-body-small");
            container.Add(label);

            _externalIdField = new DemoTextField();
            _externalIdField.name = "login_user_id_input";
            _externalIdField.AddToClassList("input-field");
            _externalIdField.RegisterValueChangedCallback(_ => ValidateInput());
            container.Add(_externalIdField);

            if (DotEnv.ShowJwt)
            {
                var jwtLabel = new Label("JWT Token (optional)");
                jwtLabel.AddToClassList("input-label");
                jwtLabel.AddToClassList("text-body-small");
                container.Add(jwtLabel);

                _jwtField = new DemoTextField { multiline = true };
                _jwtField.name = "login_user_jwt_input";
                _jwtField.AddToClassList("input-field");
                _jwtField.AddToClassList("input-field--jwt");
                _jwtField.verticalScrollerVisibility = ScrollerVisibility.Auto;
                container.Add(_jwtField);
            }

            var actions = new VisualElement();
            actions.AddToClassList("dialog-actions");

            actions.Add(CreateCancelButton());

            _confirmButton = CreateConfirmButton(_isSwitchUser ? "Switch" : "Login", OnConfirm);
            _confirmButton.name = "singleinput_confirm_button";
            _confirmButton.SetEnabled(false);
            actions.Add(_confirmButton);

            container.Add(actions);
        }

        private void ValidateInput()
        {
            _confirmButton?.SetEnabled(!string.IsNullOrWhiteSpace(_externalIdField?.value));
        }

        private void OnConfirm()
        {
            var value = _externalIdField?.value?.Trim();
            if (!string.IsNullOrEmpty(value))
            {
                _externalIdField?.Blur();
                _onConfirm?.Invoke(value, _jwtField?.value);
                Dismiss();
            }
        }
    }
}
