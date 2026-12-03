using System;
using OneSignalDemo.Models;
using OneSignalDemo.UI.Dialogs;
using OneSignalDemo.ViewModels;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI.Sections
{
    public class SendPushSectionController
    {
        private readonly AppViewModel _viewModel;
        private readonly VisualElement _dialogRoot;
        private readonly VisualElement _root;

        public Action OnInfoTap;

        public SendPushSectionController(AppViewModel viewModel, VisualElement dialogRoot)
        {
            _viewModel = viewModel;
            _dialogRoot = dialogRoot;
            _root = BuildSection();
        }

        public VisualElement Root => _root;

        private VisualElement BuildSection()
        {
            var section = SectionBuilder.CreateSection(
                "Send Push Notification",
                "send_push_section",
                () => OnInfoTap?.Invoke()
            );

            var buttonGrid = SectionBuilder.CreateButtonGrid();
            section.Add(buttonGrid);
            buttonGrid.Add(
                SectionBuilder.CreatePrimaryButton(
                    "Simple",
                    "send_simple_button",
                    () => _viewModel.SendNotification(NotificationType.Simple)
                )
            );

            buttonGrid.Add(
                SectionBuilder.CreatePrimaryButton(
                    "With Image",
                    "send_image_button",
                    () => _viewModel.SendNotification(NotificationType.WithImage)
                )
            );

            buttonGrid.Add(
                SectionBuilder.CreateSecondaryButton(
                    "With Sound",
                    "send_sound_button",
                    () => _viewModel.SendNotification(NotificationType.WithSound)
                )
            );

            buttonGrid.Add(
                SectionBuilder.CreateSecondaryButton(
                    "Custom",
                    "send_custom_button",
                    ShowCustomNotificationDialog
                )
            );

            buttonGrid.Add(
                SectionBuilder.CreateSecondaryButton(
                    "Clear All",
                    "clear_all_button",
                    () => _viewModel.ClearAllNotifications()
                )
            );

            return section;
        }

        private void ShowCustomNotificationDialog()
        {
            var dialog = new CustomNotificationDialog(
                (title, body) => _viewModel.SendCustomNotification(title, body)
            );
            dialog.Show(_dialogRoot);
        }
    }
}
