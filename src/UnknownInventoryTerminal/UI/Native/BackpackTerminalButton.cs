// SPDX-License-Identifier: GPL-3.0-only

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnknownInventoryTerminal
{
    // Use the native radial's canvas and transforms rather than recreating its screen position.
    internal sealed class BackpackTerminalButton
    {
        private readonly Ae2TerminalSkin _skin;
        private readonly BackpackButtonPress _press = new();
        private readonly Vector3[] _corners = new Vector3[4];
        private PlayerCamera? _camera, _pressCamera;
        private Body? _pressBody;
        private RectTransform? _radial, _weight;
        private Image? _image;
        private Button? _button;
        private UITooltip? _tooltip;
        private bool _artworkDirty = true, _clicked;

        internal BackpackTerminalButton(Ae2TerminalSkin skin) => _skin = skin;

        internal void RefreshArtwork() => _artworkDirty = true;

        internal void Present(PlayerCamera? camera, bool enabled)
        {
            var radial = camera ? camera!.radialMenu : null;
            if (!camera || !radial) { DestroyView(); return; }
            if (camera != _camera || radial != _radial || !_weight || !_image || _weight!.parent != radial)
            {
                DestroyView();
                _camera = camera;
                _radial = radial;
                _weight = radial!.Find("WeightImage") as RectTransform;
                if (!_weight) return;
                CreateView(_weight!);
            }

            if (!_weight!.gameObject.activeInHierarchy) { Hide(); return; }
            if (_artworkDirty)
            {
                _image!.sprite = _skin.GetSprite(Ae2Image.BackpackOpen);
                var hover = _skin.GetSprite(Ae2Image.BackpackOpenHover) ?? _image.sprite;
                _button!.spriteState = new SpriteState
                {
                    highlightedSprite = hover,
                    pressedSprite = hover,
                    selectedSprite = _skin.GetSprite(Ae2Image.BackpackOpenFocus) ?? _image.sprite,
                    disabledSprite = _skin.GetSprite(Ae2Image.BackpackOpenDisabled) ?? _image.sprite
                };
                _artworkDirty = false;
            }
            if (!_image!.sprite || !Place(camera!)) { Hide(); return; }

            if (!enabled) CancelOpen();
            _button!.interactable = enabled;
            _image.raycastTarget = enabled;
            _tooltip!.tipName = TerminalText.Get("backpack.openTerminal");
            _image.gameObject.SetActive(true);
        }

        private void CreateView(RectTransform weight)
        {
            var root = new GameObject("UIT.Backpack.OpenTerminal", typeof(RectTransform)) { layer = weight.gameObject.layer };
            root.SetActive(false);
            root.transform.SetParent(weight, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0.5f);
            rect.pivot = new Vector2(0, 0.5f);
            _image = root.AddComponent<Image>();
            _button = root.AddComponent<Button>();
            _button.targetGraphic = _image;
            _button.transition = Selectable.Transition.SpriteSwap;
            // The stock controls do not use navigation on the radial; F7 remains the keyboard entry.
            _button.navigation = new Navigation { mode = Navigation.Mode.None };
            _button.onClick.AddListener(OnClick);
            _tooltip = root.AddComponent<UITooltip>();
            _tooltip.skipLocale = true;
            _tooltip.tipDesc = string.Empty;
            _artworkDirty = true;
        }

        private bool Place(PlayerCamera camera)
        {
            var weight = _weight!;
            var weightHeight = weight.rect.height;
            if (weightHeight <= 0) return false;
            var rect = _image!.rectTransform;
            // Preserve the preview proportions and the space for the stock customize square,
            // even when the game hides that control between native drags.
            var right = weight.rect.xMax;
            if (camera.customizeOpenObject && camera.customizeOpenObject.transform is RectTransform customize &&
                customize.IsChildOf(_radial))
            {
                var center = weight.InverseTransformPoint(customize.TransformPoint(customize.rect.center));
                right = Mathf.Max(right, center.x + weightHeight / 2);
            }
            var height = Mathf.Round(weightHeight * 5f / 6f);
            rect.sizeDelta = new Vector2(height * Ae2TerminalLayout.ButtonWidth / Ae2TerminalLayout.ButtonHeight, height);
            rect.anchoredPosition = new Vector2(Mathf.Ceil(right - weight.rect.xMax + weightHeight * 0.6f), 0);

            var canvas = camera.mainCanvas;
            if (!canvas) return false;
            var renderCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            rect.GetWorldCorners(_corners);
            foreach (var corner in _corners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(renderCamera, corner);
                if (point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height) return false;
            }
            return true;
        }

        internal void SamplePress(PlayerCamera camera)
        {
            var down = Input.GetMouseButtonDown(0);
            if (down)
            {
                _pressCamera = camera;
                _pressBody = camera.body;
            }
            _press.Sample(Time.frameCount, down, Input.GetMouseButton(0), Input.GetMouseButtonUp(0), down && IsTopHit());
        }

        private bool IsTopHit()
        {
            if (!_image || !_image!.isActiveAndEnabled || !_image.raycastTarget || !EventSystem.current) return false;
            // The EventSystem selects the first valid raycast, not every hit under the pointer.
            foreach (var hit in UIUtil.GetEventSystemRaycastResults())
                if (hit.gameObject) return hit.gameObject == _image.gameObject;
            return false;
        }

        internal bool OwnsPress(PlayerCamera camera) => _press.OwnsPress && camera == _pressCamera && camera.body == _pressBody &&
            (Input.GetMouseButtonDown(0) || Input.GetMouseButton(0) || Input.GetMouseButtonUp(0));

        private void OnClick()
        {
            if (_camera && OwnsPress(_camera!) && Input.GetMouseButtonUp(0) && _press.ConfirmClick()) _clicked = true;
        }

        internal bool TakeClick(PlayerCamera? camera)
        {
            var result = _clicked && camera && camera == _pressCamera && camera!.body == _pressBody;
            _clicked = false;
            return result;
        }

        private void CancelOpen()
        {
            _press.CancelOpen();
            _clicked = false;
        }

        internal void Hide()
        {
            if (_image) _image!.gameObject.SetActive(false);
            CancelOpen();
        }

        internal void DestroyView()
        {
            Hide();
            if (_image) Object.Destroy(_image!.gameObject);
            _image = null;
            _button = null;
            _tooltip = null;
            _camera = null;
            _radial = null;
            _weight = null;
        }
    }
}
