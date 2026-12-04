using System;
using OneSignalDemo.Models;
using OneSignalDemo.ViewModels;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI.Sections
{
    public class SendIamSectionController
    {
        private static readonly InAppMessageType[] Types =
        {
            InAppMessageType.TopBanner,
            InAppMessageType.CenterModal,
            InAppMessageType.BottomBanner,
            InAppMessageType.FullScreen,
            InAppMessageType.Carousel,
            InAppMessageType.Html,
            InAppMessageType.FullBleed,
            InAppMessageType.CarouselBleed,
        };

        private readonly AppViewModel _viewModel;
        private readonly VisualElement _root;

        public Action OnInfoTap;

        public SendIamSectionController(AppViewModel viewModel)
        {
            _viewModel = viewModel;
            _root = BuildSection();
        }

        public VisualElement Root => _root;

        private VisualElement BuildSection()
        {
            var section = SectionBuilder.CreateSection(
                "Send In-App Message",
                "send_iam_section",
                () => OnInfoTap?.Invoke()
            );

            var buttonGrid = SectionBuilder.CreateButtonGrid();
            section.Add(buttonGrid);
            for (var i = 0; i < Types.Length; i++)
            {
                var type = Types[i];
                var name = $"send_iam_{type.TriggerValue()}_button";
                void Send() => _viewModel.SendInAppMessage(type);
                // The first row of four are the common layouts; the rest are secondary.
                buttonGrid.Add(
                    i < 4
                        ? SectionBuilder.CreatePrimaryButton(type.DisplayName(), name, Send)
                        : SectionBuilder.CreateSecondaryButton(type.DisplayName(), name, Send)
                );
            }

            return section;
        }
    }
}
