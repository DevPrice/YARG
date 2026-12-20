using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using YARG.Core.Input;
using YARG.Menu.HighwayConfiguration;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Player;

namespace YARG.Menu.ProfileList
{
    public partial class ProfilesMenu
    {
        private RebuildingScheme _listScheme;
        private bool _highwayConfigurationOpen;

        private void EnableNavigation()
        {
            _listScheme ??= new RebuildingScheme(BuildListScheme);
            _listScheme.MarkDirty();

            _navigationGroup.SelectionChanged += OnListSelectionChanged;
            _headerTabs.TabChanged += OnTabChangedForNavigation;

            PushListScheme().Forget();
        }

        private async UniTaskVoid PushListScheme()
        {
            // Like Navigator.PushScheme, let an open dialog close first so this lands above its scheme
            await DialogManager.Instance.WaitUntilCurrentClosed();
            if (isActiveAndEnabled)
            {
                _listScheme.Push();
            }
        }

        private void DisableNavigation()
        {
            // The center pane's scheme sits on top of the list's
            _profileCenterPane.ExitNavigation();
            _listScheme.Pop();

            _navigationGroup.SelectionChanged -= OnListSelectionChanged;
            _headerTabs.TabChanged -= OnTabChangedForNavigation;
        }

        private void Update()
        {
            _listScheme.Update();
        }

        private NavigationScheme BuildListScheme()
        {
            var entries = new List<NavigationScheme.Entry>
            {
                new(MenuAction.Red, "Menu.Common.Back", () => MenuManager.Instance.PopMenu(), hide: true),
                new(MenuAction.Up, "Menu.Common.Up", ctx => _navigationGroup.SelectPrevious(ctx.IsRepeat)),
                new(MenuAction.Down, "Menu.Common.Down", ctx => _navigationGroup.SelectNext(ctx.IsRepeat)),
                new(MenuAction.Select, "Menu.Common.NextTab", SwitchTab),
            };

            if (_currentTab is ProfileMenuTab.Profiles)
            {
                AddProfileEntries(entries);
            }
            else
            {
                AddBindingSetEntries(entries);
            }

            return new NavigationScheme(entries, true);
        }

        private void AddProfileEntries(List<NavigationScheme.Entry> entries)
        {
            if (_navigationGroup.SelectedBehaviour is ProfileView view)
            {
                // The view is destroyed whenever the list is rebuilt, which can happen before this scheme is replaced
                void OnView(Action<ProfileView> action)
                {
                    if (view != null)
                    {
                        action(view);
                    }
                }

                if (view.UnloadedRecord is not null)
                {
                    entries.Add(new(MenuAction.Yellow, "Menu.Common.Delete", () => OnView(v => v.RemoveProfile())));
                }
                else if (!PlayerContainer.IsProfileTaken(view.Profile))
                {
                    entries.Add(new(MenuAction.Green, "Menu.ProfileList.Connect",
                        () => OnView(v => v.ConnectButtonAction())));
                    entries.Add(new(MenuAction.Yellow, "Menu.Common.Delete", () => OnView(v => v.RemoveProfile())));
                }
                else
                {
                    entries.Add(new(MenuAction.Green, "Menu.ProfileList.Settings", _profileCenterPane.EnterNavigation));
                    entries.Add(new(MenuAction.Yellow, "Menu.ProfileList.Disconnect", () => OnView(v =>
                    {
                        var profile = v.Profile;
                        v.Disconnect();
                        SetSelectedProfile(profile);
                    })));

                    if (PlayerContainer.Players.Count > 1)
                    {
                        entries.Add(new(MenuAction.Left, "Menu.ProfileList.MoveProfile",
                            () => OnView(v => MoveProfileUp(v.Profile))));
                        entries.Add(new(MenuAction.Right, "Menu.ProfileList.MoveProfile",
                            () => OnView(v => MoveProfileDown(v.Profile))));
                    }
                }
            }

            entries.Add(new(MenuAction.Blue, "Menu.ProfileList.AddProfile", () => AddProfileAndSelect(false)));
            entries.Add(new(MenuAction.Orange, "Menu.ProfileList.AddBot", () => AddProfileAndSelect(true)));
        }

        private void AddBindingSetEntries(List<NavigationScheme.Entry> entries)
        {
            if (_navigationGroup.SelectedBehaviour is BindingSetView view)
            {
                entries.Add(new(MenuAction.Blue, "Menu.ProfileList.CopyBindingSet", () =>
                {
                    if (view != null)
                    {
                        view.CopyBindingSet();
                    }
                }));

                if (!view.BindingSet.IsHardcoded)
                {
                    entries.Add(new(MenuAction.Yellow, "Menu.Common.Delete", () =>
                    {
                        if (view != null)
                        {
                            view.DeleteBindingSet();
                        }
                    }));
                }
            }

            entries.Add(new(MenuAction.Orange, "Menu.ProfileList.ControllerType", () =>
                RuntimeNavigatable.OpenDropdownList(_bindingSetsFilter.GetComponentInChildren<TMP_Dropdown>())));
        }

        private void SwitchTab()
        {
            _headerTabs.SelectTabById(_currentTab is ProfileMenuTab.Profiles ? BINDINGS_TAB : PROFILES_TAB);
        }

        private void OnTabChangedForNavigation(string tabId)
        {
            _listScheme.MarkDirty();
        }

        private void OnListSelectionChanged(NavigatableBehaviour selected, SelectionOrigin selectionOrigin)
        {
            _listScheme.MarkDirty();

            if (selectionOrigin == SelectionOrigin.Navigation && selected != null)
            {
                ScrollLeftPaneTo(selected.transform);
            }
        }

        // Selects the new row too, so a controller player doesn't have to find it in the list
        private void AddProfileAndSelect(bool isBot)
        {
            RefreshProfileList(CreateProfile(isBot));

            if (_navigationGroup.SelectedBehaviour != null)
            {
                ScrollLeftPaneTo(_navigationGroup.SelectedBehaviour.transform);
            }
        }

        // The ordering editor is pointer-driven, but Back must still close it
        private void OnHighwayConfigurationOpened(DrumsHighwayConfigurationMenu menu)
        {
            if (!_highwayConfigurationOpen)
            {
                PushHighwayConfigurationScheme(menu).Forget();
            }
        }

        private async UniTaskVoid PushHighwayConfigurationScheme(DrumsHighwayConfigurationMenu menu)
        {
            _highwayConfigurationOpen = true;

            Navigator.Instance.PushSchemeImmediate(new NavigationScheme(new()
            {
                new NavigationScheme.Entry(MenuAction.Red, "Menu.Common.Back", CloseDrumsHighwayConfigurationMenu),
            }, null));

            bool cancelled = await UniTask.WaitUntil(() => menu == null || !menu.gameObject.activeSelf,
                cancellationToken: this.GetCancellationTokenOnDestroy()).SuppressCancellationThrow();

            _highwayConfigurationOpen = false;

            if (!cancelled && Navigator.Instance != null)
            {
                Navigator.Instance.PopScheme();
            }
        }
    }
}
