#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Atom.UIElements
{
    public interface IScrubbableVectorField
    {
        IReadOnlyList<ScrubbableFloatField> Components { get; }
    }

    // 每个分量复用数值框，外部只接收完整向量的变更。
    public abstract class ScrubbableVectorField<T> : BaseField<T>, IScrubbableVectorField where T : struct
    {
        private readonly ScrubbableFloatField[] axes;
        public IReadOnlyList<ScrubbableFloatField> Components => axes;
        public double Step { get => axes[0].Step; set { foreach (var axis in axes) axis.Step = value; } }
        public float MinValue { get => axes[0].MinValue; set { foreach (var axis in axes) axis.MinValue = value; } }
        public float MaxValue { get => axes[0].MaxValue; set { foreach (var axis in axes) axis.MaxValue = value; } }
        public int? Precision { get => axes[0].Precision; set { foreach (var axis in axes) axis.Precision = value; } }

        protected ScrubbableVectorField(string label, int count) : base(label, new VisualElement())
        {
            axes = new ScrubbableFloatField[count];
            NumberScrubber.ApplyStyle(this);
            AddToClassList("atom-vector");
            var inputs = this.Q(className: inputUssClassName);
            inputs.AddToClassList("atom-vector-inputs");
            for (int i = 0; i < count; i++)
            {
                int index = i;
                string title = "XYZW"[i].ToString();
                var axis = axes[i] = new ScrubbableFloatField { name = "Axis-" + title };
                axis.Scrubber.Grip.text = title;
                axis.AddToClassList("atom-vector-axis");
                inputs.Add(axis);
                axis.RegisterValueChangedCallback(evt =>
                {
                    evt.StopPropagation();
                    value = WithComponent(value, index, evt.newValue);
                });
                axis.Scrubber.Canceled += () => value = WithComponent(value, index, axis.value);
            }
            RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float width = evt.newRect.width;
                if (width <= 0) return;
                bool stacked = !string.IsNullOrEmpty(this.label) && width < count * 68 + 100;
                bool wrap = width < count * 56;
                style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
                inputs.style.flexWrap = wrap ? Wrap.Wrap : Wrap.NoWrap;
                foreach (var axis in axes) axis.style.flexBasis = wrap ? Length.Percent(40) : new Length(0);
            });
        }

        protected abstract float Component(T vector, int index);
        protected abstract T WithComponent(T vector, int index, float component);

        private T Normalize(T input)
        {
            if (axes == null) return input;
            for (int i = 0; i < axes.Length; i++)
            {
                var axis = axes[i];
                float number = (float)NumberScrub.Apply(Component(input, i), axis.MinValue, axis.MaxValue, axis.Precision);
                input = WithComponent(input, i, number);
            }
            return input;
        }

        public override T value { get => base.value; set => base.value = Normalize(value); }

        public override void SetValueWithoutNotify(T input)
        {
            base.SetValueWithoutNotify(Normalize(input));
            if (axes == null) return;
            for (int i = 0; i < axes.Length; i++)
            {
                float number = Component(value, i);
                if (!axes[i].value.Equals(number)) axes[i].SetValueWithoutNotify(number);
            }
        }
    }

    public sealed class ScrubbableVector2Field : ScrubbableVectorField<Vector2>
    {
        public ScrubbableVector2Field(string label = null) : base(label, 2) { }
        protected override float Component(Vector2 v, int index) => v[index];
        protected override Vector2 WithComponent(Vector2 v, int index, float number) { v[index] = number; return v; }
    }

    public sealed class ScrubbableVector3Field : ScrubbableVectorField<Vector3>
    {
        public ScrubbableVector3Field(string label = null) : base(label, 3) { }
        protected override float Component(Vector3 v, int index) => v[index];
        protected override Vector3 WithComponent(Vector3 v, int index, float number) { v[index] = number; return v; }
    }

    public sealed class ScrubbableVector4Field : ScrubbableVectorField<Vector4>
    {
        public ScrubbableVector4Field(string label = null) : base(label, 4) { }
        protected override float Component(Vector4 v, int index) => v[index];
        protected override Vector4 WithComponent(Vector4 v, int index, float number) { v[index] = number; return v; }
    }
}
#endif
