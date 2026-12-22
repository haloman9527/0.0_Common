#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Atom.UIElements
{
    // 保持原生数值框的键盘输入和绑定接口。宿主按需接入拖动事务。
    public interface IScrubbableField
    {
        NumberScrubber Scrubber { get; }
    }

    public sealed class NumberScrubber
    {
        public const string GripClass = "atom-scrub";
        public Label Grip { get; }
        public bool IsDragging => pointer >= 0;
        public Func<bool> CanStart { get; set; }
        public event Action Started;
        public event Action<object> ValueChanged;
        public event Action Committed;
        public event Action Canceled;
        private int pointer = -1;
        private double original, distance;
        private float previousX;
        private readonly Func<double> read;
        private readonly Action<double, double, bool> update;
        private static StyleSheet style;

        internal NumberScrubber(VisualElement field, Func<double> read, Action<double, double, bool> update)
        {
            this.read = read;
            this.update = update;
            ApplyStyle(field);
            field.AddToClassList("atom-number");
            Grip = new Label("↔") { tooltip = "左右拖动调整数值，Shift 加速，Esc 取消", focusable = true };
            Grip.AddToClassList(GripClass);
            field.Add(Grip);
            var input = field.Q(className: BaseField<double>.inputUssClassName);
            input.RegisterCallback<GeometryChangedEvent>(e => Grip.style.left = e.newRect.x + 1);
            Grip.RegisterCallback<PointerDownEvent>(Down);
            Grip.RegisterCallback<PointerMoveEvent>(Move);
            Grip.RegisterCallback<PointerUpEvent>(e => { if (e.button == 0 && e.pointerId == pointer) End(true); });
            Grip.RegisterCallback<KeyDownEvent>(e =>
            {
                if (!IsDragging || e.keyCode != KeyCode.Escape) return;
                End(false);
                e.StopPropagation();
            });
            Grip.RegisterCallback<PointerCaptureOutEvent>(e => { if (pointer == e.pointerId) End(false); });
            Grip.RegisterCallback<PointerCancelEvent>(e => { if (pointer == e.pointerId) End(false); });
            Grip.RegisterCallback<DetachFromPanelEvent>(_ => End(false));
        }

        internal static void ApplyStyle(VisualElement field)
        {
            if (!style) style = Resources.Load<StyleSheet>("AtomNumberScrub");
            if (style) field.styleSheets.Add(style);
        }

        internal void Notify(object value) => ValueChanged?.Invoke(value);

        private void Down(PointerDownEvent e)
        {
            if (e.button != 0 || IsDragging || CanStart?.Invoke() == false) return;
            Grip.Focus();
            previousX = e.position.x;
            distance = 0;
            original = read();
            pointer = e.pointerId;
            Grip.CapturePointer(pointer);
            e.StopPropagation();
            try { Started?.Invoke(); }
            catch { End(false); throw; }
        }

        private void Move(PointerMoveEvent e)
        {
            if (!IsDragging || e.pointerId != pointer) return;
            // 切换加速键只影响后续位移，避免数值突然跳变。
            distance += (e.position.x - previousX) * (e.shiftKey ? 5 : 1);
            previousX = e.position.x;
            update(original, distance, false);
            e.StopPropagation();
        }

        private void End(bool commit)
        {
            if (!IsDragging) return;
            int id = pointer;
            pointer = -1;
            if (Grip.HasPointerCapture(id)) Grip.ReleasePointer(id);
            if (commit) Committed?.Invoke();
            else
            {
                update(original, 0, true);
                Canceled?.Invoke();
            }
        }

        internal static NumberScrubber Attach<T>(BaseField<T> field, Func<double, double, T> drag, Func<double, T> convert) where T : struct
        {
            var scrub = new NumberScrubber(field, () => Convert.ToDouble(field.value), (start, delta, cancel) =>
            {
                if (cancel) field.SetValueWithoutNotify(convert(start));
                else field.value = drag(start, delta);
            });
            field.RegisterValueChangedCallback(e => { if (scrub.IsDragging) scrub.Notify(e.newValue); });
            return scrub;
        }
    }

    public sealed class ScrubbableFloatField : FloatField, IScrubbableField
    {
        public NumberScrubber Scrubber { get; }
        public double Step { get; set; } = 0.05;
        public float MinValue { get; set; } = float.MinValue;
        public float MaxValue { get; set; } = float.MaxValue;
        public int? Precision { get; set; }
        public ScrubbableFloatField(string label = null) : base(label)
        {
            isDelayed = true;
            Scrubber = NumberScrubber.Attach(this, (start, delta) =>
                (float)NumberScrub.Drag(start, delta, Step, MinValue, MaxValue, Precision ?? 5), v => (float)v);
        }

        private float Normalize(float input) => (float)NumberScrub.Apply(input, MinValue, MaxValue, Precision);
        public override float value { get => base.value; set => base.value = Normalize(value); }
        public override void SetValueWithoutNotify(float input) => base.SetValueWithoutNotify(Normalize(input));
    }

    public sealed class ScrubbableDoubleField : DoubleField, IScrubbableField
    {
        public NumberScrubber Scrubber { get; }
        public double Step { get; set; } = 0.05;
        public double MinValue { get; set; } = double.MinValue;
        public double MaxValue { get; set; } = double.MaxValue;
        public int? Precision { get; set; }
        public ScrubbableDoubleField(string label = null) : base(label)
        {
            isDelayed = true;
            Scrubber = NumberScrubber.Attach(this, (start, delta) =>
                (double)NumberScrub.Drag(start, delta, Step, MinValue, MaxValue, Precision ?? 5), v => (double)v);
        }

        private double Normalize(double input) => (double)NumberScrub.Apply(input, MinValue, MaxValue, Precision);
        public override double value { get => base.value; set => base.value = Normalize(value); }
        public override void SetValueWithoutNotify(double input) => base.SetValueWithoutNotify(Normalize(input));
    }

    public sealed class ScrubbableIntegerField : IntegerField, IScrubbableField
    {
        public NumberScrubber Scrubber { get; }
        public double Step { get; set; } = 0.25;
        public int MinValue { get; set; } = int.MinValue;
        public int MaxValue { get; set; } = int.MaxValue;

        public ScrubbableIntegerField(string label = null) : base(label)
        {
            isDelayed = true;
            Scrubber = NumberScrubber.Attach(this, (start, delta) =>
                (int)NumberScrub.Drag(start, delta, Step, MinValue, MaxValue, 0), v => (int)v);
        }

        private int Normalize(int input) => (int)NumberScrub.Apply(input, MinValue, MaxValue, 0);
        public override int value { get => base.value; set => base.value = Normalize(value); }
        public override void SetValueWithoutNotify(int input) => base.SetValueWithoutNotify(Normalize(input));
    }
}
#endif
