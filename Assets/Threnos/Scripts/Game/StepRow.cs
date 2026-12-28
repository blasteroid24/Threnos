using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>One setting: a button for less, a button for more, and a row of steps between them.</summary>
    internal sealed class StepRow
    {
        private const string FullClass = "step--full";

        private readonly VisualElement[] _steps = new VisualElement[SavedSettings.MostSteps];
        private readonly Label _word;
        private readonly string _off;

        public StepRow(VisualElement root, string name, Texts texts)
        {
            _off = texts["settings.off"];
            var row = root.Q(name);
            Less = row.Q(name + "-less");
            More = row.Q(name + "-more");
            _word = row.Q<Label>(className: "setting__word");
            var steps = row.Q(className: "steps");
            for (var i = 0; i < _steps.Length; i++)
            {
                _steps[i] = new SlantedPlate();
                _steps[i].AddToClassList("step");
                steps.Add(_steps[i]);
            }
        }

        public VisualElement Less { get; }
        public VisualElement More { get; }

        public void Show(int value)
        {
            for (var i = 0; i < _steps.Length; i++) _steps[i].EnableInClassList(FullClass, i < value);

            // A row of empty steps could also mean that it is broken.
            _word.text = value == 0 ? _off : NumberText.For(value);
        }
    }
}
