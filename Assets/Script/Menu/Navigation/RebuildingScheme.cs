using System;

namespace YARG.Menu.Navigation
{
    /// <summary>
    /// A navigation scheme whose entries depend on changing state, such as the selected row. After
    /// <see cref="MarkDirty"/>, <see cref="Update"/> rebuilds it once it is the top scheme, so schemes pushed above
    /// it (dialogs, dropdown lists) are left alone.
    /// </summary>
    public class RebuildingScheme
    {
        private readonly Func<NavigationScheme> _build;
        private NavigationScheme _current;
        private bool _dirty;

        public RebuildingScheme(Func<NavigationScheme> build)
        {
            _build = build;
        }

        public bool IsPushed => _current != null;

        public void Push()
        {
            if (_current != null)
            {
                return;
            }

            _current = _build();
            _dirty = false;
            Navigator.Instance.PushSchemeImmediate(_current);
        }

        /// <summary>
        /// Pops the navigator's top scheme, which must be this one.
        /// </summary>
        public void Pop()
        {
            if (_current == null)
            {
                return;
            }

            _current = null;
            if (Navigator.Instance != null)
            {
                Navigator.Instance.PopScheme();
            }
        }

        public void MarkDirty()
        {
            _dirty = true;
        }

        public void Update()
        {
            if (!_dirty || _current == null || !Navigator.Instance.IsTopScheme(_current))
            {
                return;
            }

            _dirty = false;
            Navigator.Instance.PopScheme();
            _current = _build();
            Navigator.Instance.PushSchemeImmediate(_current);
        }
    }
}
