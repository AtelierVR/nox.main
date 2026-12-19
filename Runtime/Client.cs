using System.Collections.Generic;
using Nox.CCK.Mods.Cores;
using Nox.CCK.Mods.Initializers;
using Cysharp.Threading.Tasks;
using Nox.Assets;
using Nox.CCK.Sessions;
using Nox.CCK.Utils;
using Nox.Worlds;
using Nox.Sessions;
using UnityEngine;

namespace Nox.Main.Runtime {
	public class Client : IClientModInitializer {
		private static IClientModCoreAPI _coreAPI;

		public void OnInitializeClient(IClientModCoreAPI api) {
			Physics.simulationMode = SimulationMode.Script;
			_coreAPI               = api;
			TaskbarActions.Install(api);
		}

		public void OnPreDisposeClient() {
			TaskbarActions.Uninstall();
		}

		private static IWorldAPI WorldAPI
			=> _coreAPI.ModAPI
				.GetMod("worlds")
				?.GetInstance<IWorldAPI>();

		private static ISessionAPI SessionAPI
			=> _coreAPI.ModAPI
				.GetMod("sessions")
				?.GetInstance<ISessionAPI>();

		public async UniTask OnPostInitializeClientAsync() {
			// Lecture de la config pour déterminer le world à charger
			var config = Config.Load();
			var sessionOptions = new Dictionary<string, object> {
				["set_current"] = true
			};

			var worldRaw = config.Get<string>("world");
			var world    = string.IsNullOrEmpty(worldRaw)
				? Identifier.Invalid
				: Identifier.Parse(worldRaw);
			var worldHash = world.GetHash();
			if (!string.IsNullOrEmpty(worldHash) && WorldAPI?.HasInCache(worldHash) == true) {
				// Hash présent dans la config et fichier trouvé dans le cache local : chargement sans fetch réseau
				sessionOptions["world_hash"] = worldHash;
				var worldIdStr = world.WithHash(null).ToString();
				if (!string.IsNullOrEmpty(worldIdStr))
					sessionOptions["world_identifier"] = worldIdStr;
				_coreAPI.LoggerAPI.Log($"Loading world from local cache using hash '{worldHash}'.");
			} else {
				// Fallback : world par défaut embarqué dans les assets
				if (!string.IsNullOrEmpty(worldHash))
					_coreAPI.LoggerAPI.LogWarning($"World hash '{worldHash}' specified in config but not found in cache. Falling back to default world.");
				sessionOptions["world"] = new ResourceIdentifier(_coreAPI.ModMetadata.Id, "worlds/default/default.unity");
			}

			if (!SessionAPI.TryMake(
				    "offline",
				    sessionOptions,
				    out var session
			    )) {
				_coreAPI.LoggerAPI.LogError("Failed to create offline session in client mod initializer.");
				return;
			}

			var ready = await session.WhenFinished();
			if (!ready) {
				_coreAPI.LoggerAPI.LogError("Offline session failed to become ready in client mod initializer.");
				return;
			}

			_coreAPI.LoggerAPI.Log("Offline session is ready in client mod initializer.");
			Physics.simulationMode = SimulationMode.Update;
		}
	}
}
