using System;
using System.Collections.Generic;

namespace Atom
{
    public static class GameModuleEntry
    {
        private static readonly List<IGameModule> s_GameModules = new List<IGameModule>();
        private static readonly Dictionary<string, IGameModule> s_GameModulesByName = new Dictionary<string, IGameModule>();
        private static readonly Dictionary<IGameModule, string> s_GameModuleNames = new Dictionary<IGameModule, string>();

        public static IGameModule GetGameModule(string name)
        {
            s_GameModulesByName.TryGetValue(name, out var module);
            return module;
        }

        public static void GetAllGameModules(List<IGameModule> modules)
        {
            modules.Clear();
            modules.AddRange(s_GameModules);
        }

        public static void RegisterGameModule<T>(string name, T module) where T : class, IGameModule
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentNullException(nameof(name));

            if (module == null)
                throw new ArgumentNullException(nameof(module));

            if (s_GameModulesByName.ContainsKey(name))
                throw new Exception($"GameModule {name} is already registered");

            if (s_GameModuleNames.ContainsKey(module))
                throw new Exception($"GameModule {module} is already registered");

            s_GameModules.Add(module);
            s_GameModulesByName.Add(name, module);
            s_GameModuleNames.Add(module, name);
            try
            {
                module.Init();
            }
            catch
            {
                try
                {
                    module.UnInit();
                }
                catch (Exception cleanupException)
                {
                    UnityEngine.Debug.LogException(cleanupException);
                }
                finally
                {
                    s_GameModules.Remove(module);
                    s_GameModulesByName.Remove(name);
                    s_GameModuleNames.Remove(module);
                }
                throw;
            }
        }

        public static void UnRegisterGameModule(IGameModule module)
        {
            if (!s_GameModuleNames.TryGetValue(module, out var name))
                return;

            try
            {
                module.UnInit();
            }
            finally
            {
                s_GameModules.Remove(module);
                s_GameModuleNames.Remove(module);
                s_GameModulesByName.Remove(name);
            }
        }

        public static void Shutdown()
        {
            // 按依赖的逆序退出，单个模块失败也继续清理其余模块。
            while (s_GameModules.Count > 0)
            {
                try
                {
                    UnRegisterGameModule(s_GameModules[s_GameModules.Count - 1]);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                }
            }

            s_GameModules.Clear();
            s_GameModulesByName.Clear();
            s_GameModuleNames.Clear();
        }

        public static void FixedUpdate()
        {
            var count = s_GameModules.Count;
            for (var i = 0; i < count; i++)
            {
                try
                {
                    s_GameModules[i].FixedUpdate();
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                }
            }
        }

        public static void Update()
        {
            var count = s_GameModules.Count;
            for (var i = 0; i < count; i++)
            {
                try
                {
                    s_GameModules[i].Update();
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                }
            }
        }

        public static void LateUpdate()
        {
            var count = s_GameModules.Count;
            for (var i = 0; i < count; i++)
            {
                try
                {
                    s_GameModules[i].LateUpdate();
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                }
            }
        }
    }
}
