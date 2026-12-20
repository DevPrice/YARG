using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;

namespace YARG.Menu.Navigation
{
    [RequireComponent(typeof(NavigationGroup), typeof(ScrollRect))]
    public class ScrollViewNavigationUpdater : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _contentTransform;

        private NavigationGroup _navigationGroup;
        private ScrollRect _scrollRect;
        private RectTransform _viewportTransform;

        private void Awake()
        {
            _navigationGroup = GetComponent<NavigationGroup>();
            _scrollRect = GetComponent<ScrollRect>();
            _contentTransform ??= _scrollRect.content;
            _viewportTransform = _scrollRect.viewport != null
                ? _scrollRect.viewport
                : GetComponent<RectTransform>();

            _navigationGroup.SelectionChanged += OnSelectionChanged;
        }

        private void OnSelectionChanged(NavigatableBehaviour selected, SelectionOrigin selectionOrigin)
        {
            // Only scroll it automatically if it's a navigation selection type
            if (selectionOrigin != SelectionOrigin.Navigation || selected == null)
                return;

            // Reveal a non-selectable heading above the first row when navigation wraps.
            if (_navigationGroup.SelectedIndex == 0)
            {
                Canvas.ForceUpdateCanvases();
                _scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            ScrollIntoView(_scrollRect, _viewportTransform, _contentTransform, selected.transform as RectTransform);
        }

        /// <summary>
        /// Scrolls <paramref name="scrollRect"/> vertically by the least amount that brings
        /// <paramref name="target"/> fully into <paramref name="viewport"/>.
        /// </summary>
        public static void ScrollIntoView(ScrollRect scrollRect, RectTransform viewport,
            RectTransform content, RectTransform target)
        {
            Canvas.ForceUpdateCanvases();

            if (scrollRect.ScrollableHeight() <= 0f)
            {
                scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            if (target == null) return;

            var viewportBounds = new Bounds(viewport.rect.center, viewport.rect.size);
            var selectedBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                viewport, target);

            // If this is the first selectable row after a heading, keep that heading in view
            // as well. This lets headings remain display-only without losing their context
            // while navigating through a long list.
            int siblingIndex = target.GetSiblingIndex();
            if (siblingIndex > 0 &&
                target.parent.GetChild(siblingIndex - 1) is RectTransform previousSibling &&
                previousSibling.GetComponent<NavigatableBehaviour>() == null)
            {
                var previousBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                    viewport, previousSibling);
                selectedBounds.Encapsulate(previousBounds);
            }

            var newPos = content.anchoredPosition.y;
            if (selectedBounds.max.y > viewportBounds.max.y)
            {
                newPos -= selectedBounds.max.y - viewportBounds.max.y;
            }
            else if (selectedBounds.min.y < viewportBounds.min.y)
            {
                newPos += viewportBounds.min.y - selectedBounds.min.y;
            }
            else
            {
                return;
            }

            newPos = Mathf.Clamp(newPos, 0f, scrollRect.ScrollableHeight());
            content.anchoredPosition = content.anchoredPosition.WithY(newPos);
        }

        private void OnDestroy()
        {
            _navigationGroup.SelectionChanged -= OnSelectionChanged;
        }
    }
}
