using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Input;
using YARG.Helpers.Extensions;
using YARG.Menu.Navigation;

namespace YARG.Menu.ProfileList
{
    public partial class ProfileCenterPane
    {
        private const float NOTE_SPEED_STEP     = 0.5f;
        private const float HIGHWAY_LENGTH_STEP = 0.1f;

        private NavigationGroup _navigationGroup;
        private RebuildingScheme _scheme;
        private ScrollRect _settingsScrollRect;

        // In visual order. The controller and microphone entries are rebuilt with their lists, so they're
        // inserted after their section's own navigatable on every rebuild.
        private readonly List<NavigatableBehaviour> _staticNavigatables = new();
        private NavigatableBehaviour _controllersNavigatable;
        private NavigatableBehaviour _microphonesNavigatable;

        private readonly List<ControllerEntryView> _controllerEntries = new();
        private readonly List<MicrophoneEntryView> _microphoneEntries = new();
        private readonly Dictionary<NavigatableBehaviour, NavigationScheme.Entry> _contextEntries = new();

        private TMP_InputField _steppedField;
        private Color _steppedFieldColor;

        /// <summary>
        /// Whether menu navigation is moving through the center pane rather than the profile list.
        /// </summary>
        public bool IsNavigating => _scheme is { IsPushed: true };

        private void InitializeNavigation()
        {
            _navigationGroup = _contents.AddComponent<NavigationGroup>();
            _navigationGroup.SelectionChanged += OnNavigationSelectionChanged;
            _scheme = new RebuildingScheme(BuildScheme);
            _settingsScrollRect = _sidebarContent.GetComponentInParent<ScrollRect>(true);

            AddStaticNavigatable(_nameContainer, () => SetNameEditMode(true), _profileName);
            AddStaticNavigatable(_editButton, () => ClickIfInteractable(_editButton));
            AddStaticNavigatable(_deleteButton, () => ClickIfInteractable(_deleteButton));
            AddStaticNavigatable(_overviewButton, () => ClickIfInteractable(_overviewButton));

            var controllersRow = _controllersList.transform.parent;
            var microphonesRow = _microphonesList.transform.parent;
            foreach (Transform row in _sidebarContent.transform)
            {
                if (row == controllersRow)
                {
                    _controllersNavigatable = AddStaticNavigatable(row.gameObject, AddController);
                }
                else if (row == microphonesRow)
                {
                    _microphonesNavigatable = AddStaticNavigatable(row.gameObject, AddMicrophone);
                }
                else
                {
                    AddRowNavigation(row);
                }
            }
        }

        private void OnDisable()
        {
            ExitNavigation();
        }

        private void Update()
        {
            _scheme.Update();
        }

        private void AddRowNavigation(Transform row)
        {
            // Checked before toggles because a dropdown's item template contains one
            var dropdown = row.GetComponentInChildren<TMP_Dropdown>(true);
            if (dropdown != null)
            {
                AddStaticNavigatable(row.gameObject, () => RuntimeNavigatable.OpenDropdownList(dropdown));
                return;
            }

            var toggle = row.GetComponentInChildren<Toggle>(true);
            if (toggle != null)
            {
                AddStaticNavigatable(row.gameObject, () =>
                {
                    if (toggle.interactable)
                    {
                        toggle.isOn = !toggle.isOn;
                    }
                });
                return;
            }

            // The note speed and highway length fields share a row, so each field's half is its own entry
            var fields = row.GetComponentsInChildren<TMP_InputField>(true);
            if (fields.Length > 0)
            {
                foreach (var field in fields)
                {
                    var target = fields.Length > 1 ? GetChildContaining(row, field.transform) : row;
                    AddStaticNavigatable(target.gameObject, () => StartSteppingField(field));
                }
                return;
            }

            if (row.GetComponentInChildren<Button>(true) != null)
            {
                AddStaticNavigatable(row.gameObject, () => ClickIfInteractable(row.gameObject));
            }
        }

        private NavigatableBehaviour AddStaticNavigatable(GameObject target, Action confirm, TMP_Text label = null)
        {
            var nav = RuntimeNavigatable.Attach(target, confirm);

            // Tint the row's label like the settings menu does, on top of the row's own highlight
            label ??= target.transform.Find("Option Name")?.GetComponent<TMP_Text>();
            if (label != null)
            {
                var defaultColor = label.color;
                var baseVisual = nav.SelectionVisual;
                nav.SelectionVisual = selected =>
                {
                    baseVisual?.Invoke(selected);

                    var color = RuntimeNavigatable.SelectedTextColor;
                    color.a = defaultColor.a;
                    label.color = selected ? color : defaultColor;
                };
            }

            _staticNavigatables.Add(nav);
            return nav;
        }

        private static Transform GetChildContaining(Transform parent, Transform descendant)
        {
            var current = descendant;
            while (current.parent != null && current.parent != parent)
            {
                current = current.parent;
            }

            return current;
        }

        private static void ClickIfInteractable(GameObject target)
        {
            var button = target.GetComponentInChildren<Button>(true);
            if (button != null && button.interactable)
            {
                button.onClick.Invoke();
            }
        }

        /// <summary>
        /// Puts the navigation group back in visual order after the controller or microphone list changes.
        /// </summary>
        private void RebuildNavigation()
        {
            var previous = _navigationGroup.SelectedBehaviour;
            int previousIndex = _navigationGroup.SelectedIndex ?? 0;

            _navigationGroup.ClearNavigatables();
            _contextEntries.Clear();

            foreach (var nav in _staticNavigatables)
            {
                _navigationGroup.AddNavigatable(nav);

                if (nav == _controllersNavigatable)
                {
                    foreach (var entry in _controllerEntries)
                    {
                        AddControllerEntryNavigation(entry);
                    }
                }
                else if (nav == _microphonesNavigatable)
                {
                    foreach (var entry in _microphoneEntries)
                    {
                        AddMicrophoneEntryNavigation(entry);
                    }
                }
            }

            if (!IsNavigating)
            {
                return;
            }

            // A removed entry leaves the selection where it was, on whatever took its place
            int index = -1;
            var navigatables = _navigationGroup.Navigatables;
            for (int i = 0; i < navigatables.Count; i++)
            {
                if (navigatables[i] == previous)
                {
                    index = i;
                    break;
                }
            }

            SelectNearest(index >= 0 ? index : previousIndex);
        }

        private void SelectNearest(int index)
        {
            var navigatables = _navigationGroup.Navigatables;
            index = Mathf.Clamp(index, 0, navigatables.Count - 1);

            for (int i = index; i < navigatables.Count; i++)
            {
                if (navigatables[i].gameObject.activeInHierarchy)
                {
                    _navigationGroup.SelectAt(i, SelectionOrigin.Navigation);
                    return;
                }
            }

            for (int i = index - 1; i >= 0; i--)
            {
                if (navigatables[i].gameObject.activeInHierarchy)
                {
                    _navigationGroup.SelectAt(i, SelectionOrigin.Navigation);
                    return;
                }
            }
        }

        private void AddControllerEntryNavigation(ControllerEntryView entry)
        {
            var header = entry.transform.Find("Header");
            if (header != null)
            {
                var nav = GetOrAttach(header.gameObject, entry.ToggleDrawer);
                _contextEntries[nav] = new(MenuAction.Yellow, "Menu.ProfileList.RemoveDevice", () =>
                {
                    if (entry != null)
                    {
                        entry.Remove();
                    }
                });
            }

            AddBindingSetRowNavigation(entry, "Expanded/Gameplay", () => entry.JumpToGameplayBindingSet());
            AddBindingSetRowNavigation(entry, "Expanded/Menu", () => entry.JumpToMenuBindingSet());
        }

        private void AddBindingSetRowNavigation(ControllerEntryView entry, string path, Action jumpToBindings)
        {
            var row = entry.transform.Find(path);
            var dropdown = row != null ? row.GetComponentInChildren<TMP_Dropdown>(true) : null;
            if (dropdown == null)
            {
                return;
            }

            var nav = GetOrAttach(row.gameObject, () => RuntimeNavigatable.OpenDropdownList(dropdown));
            _contextEntries[nav] = new(MenuAction.Blue, "Menu.ProfileList.ViewBindings", () =>
            {
                if (entry != null)
                {
                    jumpToBindings();
                }
            });
        }

        private void AddMicrophoneEntryNavigation(MicrophoneEntryView entry)
        {
            if (!entry.TryGetComponent<RuntimeNavigatable>(out var nav))
            {
                var name = entry.transform.Find("Name")?.GetComponent<TMP_Text>();
                nav = name != null
                    ? RuntimeNavigatable.AttachTextHighlight(entry.gameObject, null, name)
                    : RuntimeNavigatable.AttachTextHighlight(entry.gameObject, null);
            }

            _navigationGroup.AddNavigatable(nav);
            _contextEntries[nav] = new(MenuAction.Yellow, "Menu.ProfileList.RemoveDevice", () =>
            {
                if (entry != null)
                {
                    entry.Remove();
                }
            });
        }

        // Entries outlive a rebuild when only the other device list was refreshed
        private RuntimeNavigatable GetOrAttach(GameObject target, Action confirm)
        {
            if (!target.TryGetComponent<RuntimeNavigatable>(out var nav))
            {
                nav = RuntimeNavigatable.Attach(target, confirm);
            }

            _navigationGroup.AddNavigatable(nav);
            return nav;
        }

        private NavigationScheme BuildScheme()
        {
            var entries = new List<NavigationScheme.Entry>
            {
                new(MenuAction.Up, "Menu.Common.Up", ctx => _navigationGroup.SelectPrevious(ctx.IsRepeat)),
                new(MenuAction.Down, "Menu.Common.Down", ctx => _navigationGroup.SelectNext(ctx.IsRepeat)),
                new(MenuAction.Green, "Menu.Common.Confirm", () => _navigationGroup.ConfirmSelection()),
                new(MenuAction.Red, "Menu.Common.Back", ExitNavigation),
            };

            var selected = _navigationGroup.SelectedBehaviour;
            if (selected != null && _contextEntries.TryGetValue(selected, out var contextEntry))
            {
                entries.Add(contextEntry);
            }

            return new NavigationScheme(entries, true);
        }

        /// <summary>
        /// Moves menu navigation from the profile list into the center pane. Back returns to the list.
        /// </summary>
        public void EnterNavigation()
        {
            if (IsNavigating || !_contents.activeSelf)
            {
                return;
            }

            _scheme.Push();

            _settingsScrollRect.verticalNormalizedPosition = 1f;
            _navigationGroup.SelectFirst(SelectionOrigin.Navigation);
        }

        /// <summary>
        /// Returns menu navigation to the profile list. Does nothing if the center pane isn't being navigated.
        /// </summary>
        public void ExitNavigation()
        {
            if (!IsNavigating)
            {
                return;
            }

            StopSteppingField();
            _navigationGroup.ClearSelection();
            _scheme.Pop();
        }

        private void OnNavigationSelectionChanged(NavigatableBehaviour selected, SelectionOrigin selectionOrigin)
        {
            // Stepping applies to the field it started on; a click elsewhere ends it
            StopSteppingField();
            _scheme.MarkDirty();

            if (selectionOrigin == SelectionOrigin.Navigation && selected != null &&
                selected.transform.IsChildOf(_sidebarContent.transform))
            {
                _settingsScrollRect.ScrollIntoView((RectTransform) selected.transform);
            }
        }

        /// <summary>
        /// Lets Up and Down step a numeric field, since a controller can't type into it.
        /// </summary>
        private void StartSteppingField(TMP_InputField field)
        {
            if (!field.interactable)
            {
                return;
            }

            StopSteppingField();

            _steppedField = field;
            _steppedFieldColor = field.textComponent.color;
            field.textComponent.color = RuntimeNavigatable.SelectedTextColor;

            Navigator.Instance.PushSchemeImmediate(new NavigationScheme(new()
            {
                new NavigationScheme.Entry(MenuAction.Up, "Menu.Common.Increase", () => StepField(field, 1)),
                new NavigationScheme.Entry(MenuAction.Down, "Menu.Common.Decrease", () => StepField(field, -1)),
                new NavigationScheme.Entry(MenuAction.Green, "Menu.Common.Confirm", StopSteppingField),
                new NavigationScheme.Entry(MenuAction.Red, "Menu.Common.Back", StopSteppingField),
            }, null));
        }

        private void StopSteppingField()
        {
            if (_steppedField == null)
            {
                return;
            }

            _steppedField.textComponent.color = _steppedFieldColor;
            _steppedField = null;

            if (Navigator.Instance != null)
            {
                Navigator.Instance.PopScheme();
            }
        }

        private void StepField(TMP_InputField field, int direction)
        {
            float.TryParse(field.text, NumberStyles.Float, CultureInfo.CurrentCulture, out float value);

            float step = field == _noteSpeedField ? NOTE_SPEED_STEP
                : field == _highwayLengthField ? HIGHWAY_LENGTH_STEP
                : 1f;

            field.SetTextWithoutNotify((value + direction * step).ToString(CultureInfo.CurrentCulture));

            // The change handlers parse, clamp and reformat the value, as they do after typing
            if (field == _noteSpeedField)
            {
                ChangeNoteSpeed();
            }
            else if (field == _highwayLengthField)
            {
                ChangeHighwayLength();
            }
            else
            {
                ChangeInputCalibration();
            }
        }
    }
}
