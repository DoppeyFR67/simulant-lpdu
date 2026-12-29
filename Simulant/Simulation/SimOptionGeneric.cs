using Simulant.Simulation.Options;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;

namespace Simulant.Simulation
{
    public abstract class SimOption<T> : SimOptionBase
    {
        protected T _default;

        protected SimOption()
        {
        }

        protected SimOption(string propName, string labelText, T defaultValue, string hint)
        {
            PropertyName = propName;
            _labelText = labelText;
            _default = defaultValue;
            _hint = hint;
        }

        internal abstract T GetValue();
        protected abstract void SetValue(T value);

        internal override string SerializeValue()
        {
            var value = GetValue();
            return EqualityComparer<T>.Default.Equals(value, _default) ? null :
                TypeDescriptor.GetConverter(typeof(T)).ConvertToInvariantString(value);
        }

        internal static T DeserializeValue(string value)
            => (T)TypeDescriptor.GetConverter(typeof(T)).ConvertFromInvariantString(value);

        internal override void RestoreValue(string value) => SetValue(DeserializeValue(value));

        internal override void ApplyValue(object target, PropertyInfo property, Random random)
        {
            if (!property.CanWrite)
                throw new InvalidOperationException($"Option property {PropertyName} is read-only.");
            if (property.PropertyType != typeof(T))
                throw new InvalidOperationException($"Option {PropertyName} has type {typeof(T).Name}, but the property has type {property.PropertyType.Name}.");

            var value = GetValue();
            property.SetValue(target, typeof(T).IsEnum ? value.ResolveRandom(random) : value);
        }
    }
}
