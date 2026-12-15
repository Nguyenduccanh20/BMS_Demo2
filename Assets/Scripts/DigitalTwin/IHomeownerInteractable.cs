using System.Collections.Generic;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Interface chuẩn cho mọi thiết bị/công tắc/cửa mà nhân vật Chủ nhà có thể tương tác (phím E hoặc click).
    /// Thiết kế sẵn để bước tiếp theo gắn trực tiếp các nút công tắc điều khiển đèn, rèm, điều hòa, cổng, cửa...
    /// </summary>
    public interface IHomeownerInteractable
    {
        string InteractionPrompt { get; }
        Vector3 InteractionPoint { get; }
        float InteractionRadius { get; }
        bool CanInteractFrom(Vector3 observerPosition);
        void Interact(HomeownerCharacterController homeowner);
    }

    /// <summary>
    /// Danh bạ nhẹ lưu các đối tượng tương tác đang hoạt động (0 allocation mỗi frame).
    /// </summary>
    public static class HomeownerInteractableRegistry
    {
        private static readonly List<IHomeownerInteractable> Registered = new List<IHomeownerInteractable>();

        public static IReadOnlyList<IHomeownerInteractable> All => Registered;

        public static void Register(IHomeownerInteractable item)
        {
            if (item != null && !Registered.Contains(item))
            {
                Registered.Add(item);
            }
        }

        public static void Unregister(IHomeownerInteractable item)
        {
            if (item != null)
            {
                Registered.Remove(item);
            }
        }
    }
}
