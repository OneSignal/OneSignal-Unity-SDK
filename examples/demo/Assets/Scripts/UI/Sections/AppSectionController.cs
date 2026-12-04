using System;
using OneSignalDemo.UI;
using OneSignalDemo.ViewModels;
using UnityEngine;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI.Sections
{
    public class AppSectionController
    {
        private readonly AppViewModel _viewModel;
        private readonly VisualElement _root;
        private VisualElement _guidanceBanner;
        private VisualElement _appIdRow;
        private SwitchToggle _consentToggle;
        private SwitchToggle _privacyToggle;
        private VisualElement _privacyRow;
        private VisualElement _privacyDivider;

        public AppSectionController(AppViewModel viewModel)
        {
            _viewModel = viewModel;
            _root = BuildSection();
        }

        public VisualElement Root => _root;

        private VisualElement BuildSection()
        {
            var section = SectionBuilder.CreateSection("App", "app_section");

            _guidanceBanner = CreateGuidanceBanner();
            UpdateGuidanceBanner();
            section.Add(_guidanceBanner);

            var appCard = SectionBuilder.CreateCard("app_id_card");
            _appIdRow = SectionBuilder.CreateInlineKeyValue(
                "App ID",
                _viewModel.AppId,
                "app_id",
                copyable: true
            );
            appCard.Add(_appIdRow);
            appCard.Add(SectionBuilder.CreateDivider());

            var consentRow = SectionBuilder.CreateToggleRow(
                "Consent Required",
                "Require consent before SDK processes data",
                "consent_required_toggle",
                _viewModel.ConsentRequired,
                OnConsentRequiredChanged
            );
            _consentToggle = consentRow.Q<SwitchToggle>();
            appCard.Add(consentRow);

            _privacyDivider = SectionBuilder.CreateDivider();
            _privacyDivider.style.display = _viewModel.ConsentRequired
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            appCard.Add(_privacyDivider);

            _privacyRow = SectionBuilder.CreateToggleRow(
                "Privacy Consent",
                "Consent given for data collection",
                "privacy_consent_toggle",
                _viewModel.PrivacyConsentGiven,
                OnPrivacyConsentChanged
            );
            _privacyToggle = _privacyRow.Q<SwitchToggle>();
            _privacyRow.style.display = _viewModel.ConsentRequired
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            appCard.Add(_privacyRow);
            section.Add(appCard);

            return section;
        }

        private static VisualElement CreateGuidanceBanner()
        {
            var banner = new VisualElement();
            banner.name = "guidance_banner";
            banner.AddToClassList("guidance-banner");

            var icon = new Label(MaterialIcons.Info);
            icon.AddToClassList("guidance-icon");
            banner.Add(icon);

            var texts = new VisualElement();
            texts.AddToClassList("guidance-texts");
            var text = new Label("Set your App ID and rebuild to test all features");
            text.AddToClassList("guidance-text");
            texts.Add(text);
            var link = new Label("Create an app at onesignal.com");
            link.AddToClassList("guidance-link");
            link.RegisterCallback<ClickEvent>(_ => Application.OpenURL("https://onesignal.com"));
            texts.Add(link);
            banner.Add(texts);

            return banner;
        }

        public void Refresh()
        {
            UpdateGuidanceBanner();
            SectionBuilder.SetInlineValue(_appIdRow, _viewModel.AppId);
            _consentToggle.SetValueWithoutNotify(_viewModel.ConsentRequired);
            _privacyToggle.SetValueWithoutNotify(_viewModel.PrivacyConsentGiven);
            _privacyDivider.style.display = _viewModel.ConsentRequired
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            _privacyRow.style.display = _viewModel.ConsentRequired
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        private void UpdateGuidanceBanner() =>
            _guidanceBanner.style.display =
                _viewModel.AppId == AppBootstrapper.DefaultAppId
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;

        private void OnConsentRequiredChanged(bool value) => _viewModel.SetConsentRequired(value);

        private void OnPrivacyConsentChanged(bool value) => _viewModel.SetPrivacyConsent(value);
    }
}
