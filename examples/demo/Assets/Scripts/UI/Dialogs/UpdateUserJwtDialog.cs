using System;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI.Dialogs
{
    public class UpdateUserJwtDialog : DialogBase
    {
        private readonly string _initialExternalId;
        private readonly Action<string, string> _onConfirm;
        private TextField _externalIdField;
        private TextField _jwtField;
        private Button _confirmButton;
        private bool _submitted;

        public UpdateUserJwtDialog(string initialExternalId, Action<string, string> onConfirm)
        {
            _initialExternalId = initialExternalId;
            _onConfirm = onConfirm;
        }

        protected override void BuildContent(VisualElement container)
        {
            var title = new Label("Update User JWT");
            title.AddToClassList("dialog-title");
            title.AddToClassList("text-dialog-title");
            container.Add(title);

            var label = new Label("External User Id");
            label.AddToClassList("input-label");
            label.AddToClassList("text-body-small");
            container.Add(label);

            _externalIdField = new TextField();
            _externalIdField.name = "update_jwt_external_id_input";
            _externalIdField.AddToClassList("input-field");
            _externalIdField.SetValueWithoutNotify(_initialExternalId ?? "");
            _externalIdField.RegisterValueChangedCallback(_ => ValidateInput());
            container.Add(_externalIdField);

            var jwtLabel = new Label("JWT Token");
            jwtLabel.AddToClassList("input-label");
            jwtLabel.AddToClassList("text-body-small");
            container.Add(jwtLabel);

            _jwtField = new TextField { multiline = true };
            _jwtField.name = "update_jwt_token_input";
            _jwtField.AddToClassList("input-field");
            _jwtField.AddToClassList("input-field--jwt");
            _jwtField.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _jwtField.RegisterValueChangedCallback(_ => ValidateInput());
            container.Add(_jwtField);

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
                    && !string.IsNullOrWhiteSpace(_jwtField?.value)
            );
        }

        private void OnConfirm()
        {
            // The E2E accessibility tap fallback can deliver a second click before Dismiss().
            if (_submitted)
                return;

            var externalId = _externalIdField?.value?.Trim();
            var jwt = _jwtField?.value?.Trim();
            if (string.IsNullOrEmpty(externalId) || string.IsNullOrEmpty(jwt))
                return;

            _submitted = true;
            _confirmButton?.SetEnabled(false);
            _externalIdField?.Blur();
            _onConfirm?.Invoke(externalId, jwt);
            Dismiss();
        }
    }
}
