using System;
using System.Collections.Generic;
using System.Reflection;

namespace Simulant.Simulation.Options
{
    /// <summary> 带有此属性的枚举值会在开始模拟时自动随机化为指定的枚举值选项之一。 </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public sealed class RandomEnumAttribute : Attribute
    {
        private readonly object[] _choices;
        public object[] Choices => (object[])_choices.Clone();

        public Type EnumType { get; private set; }

        public RandomEnumAttribute(params object[] enumChoices)
        {
            if (enumChoices == null || enumChoices.Length == 0)
                throw new ArgumentException("RandomEnum needs at least one choice.", nameof(enumChoices));

            Type enumType = enumChoices[0]?.GetType();

            if (enumType?.IsEnum != true)
                throw new ArgumentException($"RandomEnum type {enumType?.Name ?? "(null)"} must be an enum value.", nameof(enumChoices));

            for (int i = 1; i < enumChoices.Length; i++)
            {
                var choice = enumChoices[i] ?? throw new ArgumentException("RandomEnum choices cannot contain null.", nameof(enumChoices));
                var type = choice.GetType();

                if (type != enumType)
                {
                    throw new ArgumentException($"RandomEnum choices mix different enum types: {type.FullName}, {enumType.FullName}.", nameof(enumChoices));
                }
            }

            EnumType = enumType;
            _choices = enumChoices;
        }

    }

    public static class RandomEnumAttributeExtension
    {
        private static readonly Random _fallbackRandom = new Random();
        private static readonly object _lock = new object();

        /// <summary>
        /// 按 <see cref="RandomEnumAttribute"/> 指定的选项递归随机选择，直到得到不带该属性的枚举值。<br />
        /// 对于普通枚举值则直接返回原始值。
        /// </summary>
        public static T ResolveRandom<T>(this T @enum)
            => ResolveRandom(@enum, null);

        public static T ResolveRandom<T>(this T @enum, Random random)
        {
            if (!typeof(T).IsEnum)
                throw new InvalidOperationException($"ResolveRandom only works on enums, but got {typeof(T).FullName}.");

            if (random != null)
                return ResolveChoices(@enum, random);

            lock (_lock)
                return ResolveChoices(@enum, _fallbackRandom);
        }

        private static T ResolveChoices<T>(T value, Random random)
        {
            var enumType = typeof(T);
            var visited = new HashSet<T>();
            while (true)
            {
                var attr = enumType.GetField(value.ToString())?.GetCustomAttribute<RandomEnumAttribute>();
                if (attr == null)
                    return value;

                if (attr.EnumType != enumType)
                    throw new InvalidOperationException($"RandomEnum type mismatch: the field is {enumType.FullName}, but the choices are {attr.EnumType.FullName}.");
                if (!visited.Add(value))
                    throw new InvalidOperationException($"RandomEnum refers to itself: {enumType.FullName}.{value}.");

                var choices = attr.Choices;
                value = (T)choices[random.Next(choices.Length)];
            }
        }
    }
}
