#region 注 释

/***
 *
 *  Title:
 *
 *  Description:
 *      反射操作及缓存
 *  Date:
 *  Version:
 *  Writer: 半只龙虾人
 *  Github: https://github.com/haloman9527
 *  Blog: https://www.haloman.net/
 *
 */

#endregion

using System;
using System.Collections.Generic;
using System.Reflection;

namespace Atom
{
    public static class TypesCache
    {
        private static bool s_Initialized;
        private static List<Type> s_AllTypes;

        public static IReadOnlyList<Type> AllTypes
        {
            get
            {
                Init();
                return s_AllTypes;
            }
        }

        public static void Init(bool force = false)
        {
            if (!force && s_Initialized)
                return;

            if (s_AllTypes == null)
                s_AllTypes = new List<Type>(512);
            else
                s_AllTypes.Clear();

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.FullName.StartsWith("UnityEngine.CoreModule")) continue;
#if UNITY_5_3_OR_NEWER
                if (!assembly.FullName.Contains("Version=0.0.0")) continue;
#else
                // 独立宿主和插件可以使用正式版本号。只扫描本程序集、直接引用它的应用和原有零版本程序集。
                var current = typeof(TypesCache).Assembly;
                if (assembly.IsDynamic || assembly != current && !assembly.FullName.Contains("Version=0.0.0") &&
                    !Array.Exists(assembly.GetReferencedAssemblies(), reference => reference.Name == current.GetName().Name)) continue;
#endif
                s_AllTypes.AddRange(assembly.GetTypes());
            }

            s_Initialized = true;
        }

#if UNITY_EDITOR
        public static IEnumerable<Type> GetTypesWithAttribute(Type attributeType)
        {
            var types = UnityEditor.TypeCache.GetTypesWithAttribute(attributeType);
            foreach (var type in types)
            {
                yield return type;
            }
        }

        public static IEnumerable<Type> GetTypesWithAttribute<T>() where T : Attribute
        {
            return GetTypesWithAttribute(TypeCache<T>.TYPE);
        }

        public static IEnumerable<Type> GetTypesDerivedFrom(Type parentType)
        {
            var types = UnityEditor.TypeCache.GetTypesDerivedFrom(parentType);
            foreach (var type in types)
            {
                yield return type;
            }
        }

        public static IEnumerable<Type> GetTypesDerivedFrom<T>()
        {
            return GetTypesDerivedFrom(TypeCache<T>.TYPE);
        }

        public static IEnumerable<MethodInfo> GetMethodsWithAttribute(Type attributeType)
        {
            var methods = UnityEditor.TypeCache.GetMethodsWithAttribute(attributeType);
            foreach (var method in methods)
            {
                yield return method;
            }
        }

        public static IEnumerable<MethodInfo> GetMethodsWithAttribute<T>() where T : Attribute
        {
            return GetMethodsWithAttribute(TypeCache<T>.TYPE);
        }
#else
        public static IEnumerable<Type> GetTypesWithAttribute(Type attributeType, bool inherit = true)
        {
            Init();
            foreach (var type in AllTypes)
            {
                if (!type.IsDefined(attributeType, inherit))
                    continue;
                yield return type;
            }
        }

        public static IEnumerable<Type> GetTypesWithAttribute<T>(bool inherit = true) where T : Attribute
        {
            return GetTypesWithAttribute(TypeCache<T>.TYPE, inherit);
        }

        public static IEnumerable<Type> GetTypesDerivedFrom(Type parentType)
        {
            Init();
            foreach (var type in AllTypes)
            {
                if (type == parentType)
                    continue;
                if (!parentType.IsAssignableFrom(type))
                    continue;
                yield return type;
            }
        }

        public static IEnumerable<Type> GetTypesDerivedFrom<T>()
        {
            return GetTypesDerivedFrom(TypeCache<T>.TYPE);
        }

        public static IEnumerable<MethodInfo> GetMethodsWithAttribute(Type attributeType, bool inherit = true)
        {
            Init();
            foreach (var type in AllTypes)
            {
                foreach (var method in type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                {
                    if (!method.IsDefined(attributeType, inherit))
                        continue;
                    yield return method;
                }
            }
        }

        public static IEnumerable<MethodInfo> GetMethodsWithAttribute<T>(bool inherit = true) where T : Attribute
        {
            return GetMethodsWithAttribute(TypeCache<T>.TYPE, inherit);
        }
#endif
    }
}