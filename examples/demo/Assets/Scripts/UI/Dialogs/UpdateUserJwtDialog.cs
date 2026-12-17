using System;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI.Dialogs
{
    public class UpdateUserJwtDialog : DialogBase
    {
        private readonly string _externalId;
        private readonly Action<string, string> _onConfirm;
        private TextField _externalIdField;
        private TextField _tokenField;
        private Button _confirmButton;
        private bool _submitted;

        public UpdateUserJwtDialog(string externalId, Action<string, string> onConfirm)
        {
            _externalId = externalId;
            _onConfirm = onConfirm;
        }

        protected override void BuildContent(VisualElement container)
        {
            var title = new Label("Update User JWT");
            title.AddToClassList("dialog-title");
            title.AddToClassList("text-dialog-title");
            container.Add(title);

            var idLabel = new Label("External User Id");
            idLabel.AddToClassList("input-label");
            idLabel.AddToClassList("text-body-small");
            container.Add(idLabel);

            _externalIdField = new DemoTextField { value = _externalId ?? "" };
            _externalIdField.name = "update_jwt_external_id_input";
            _externalIdField.AddToClassList("input-field");
            _externalIdField.RegisterValueChangedCallback(_ => ValidateInput());
            container.Add(_externalIdField);

            var tokenLabel = new Label("JWT Token");
            tokenLabel.AddToClassList("input-label");
            tokenLabel.AddToClassList("text-body-small");
            container.Add(tokenLabel);

            _tokenField = new DemoTextField { multiline = true };
            _tokenField.name = "update_jwt_token_input";
            _tokenField.AddToClassList("input-field");
            _tokenField.AddToClassList("input-field--jwt");
            _tokenField.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _tokenField.RegisterValueChangedCallback(_ => ValidateInput());
            container.Add(_tokenField);

            var actions = new VisualElement();
            actions.AddToClassList("dialog-actions");

            actions.Add(CreateCancelButton());

            _confirmButton = CreateConfirmButton("Update", OnConfirm);
            _confirmButton.name = "update_jwt_confirm_button";
            _confirmButton.SetEnabled(false);
            actions.Add(_confirmButton);

            container.Add(actions);
        }

        private void ValidateInput()
        {
            _confirmButton?.SetEnabled(
                !string.IsNullOrWhiteSpace(_externalIdField?.value)
                    && !string.IsNullOrWhiteSpace(_tokenField?.value)
            );
        }

        private void OnConfirm()
        {
            // Rapid double-taps and the E2E tap fallback can both deliver a second click.
            if (_submitted)
                return;

            var externalId = _externalIdField?.value?.Trim();
            var token = _tokenField?.value?.Trim();
            if (string.IsNullOrEmpty(externalId) || string.IsNullOrEmpty(token))
                return;

            _submitted = true;
            _confirmButton?.SetEnabled(false);
            _externalIdField?.Blur();
            _tokenField?.Blur();
            _onConfirm?.Invoke(externalId, token);
            Dismiss();
        }
    }
}
