using AdminToys;
using LabApi.Features.Wrappers;
using Mirror;
using PlayerRoles.FirstPersonControl;
using ProjectMER.Patches;
using UnityEngine;
using PrimitiveObjectToy = AdminToys.PrimitiveObjectToy;

namespace ProjectMER.Features.Objects;

public partial class SchematicObject
{
	public bool DistanceCullingEnabled { get; private set; } = true;
	public float ShowDistance { get; private set; } = 50f;
	public float HideDistance { get; private set; } = 80f;
	/// <summary>Number of ready connections currently eligible to observe this model.</summary>
	public int ObserverCount => _desiredObservers.Count;
	public long VisibilityShows { get; private set; }
	public long VisibilityHides { get; private set; }

	/// <summary>Enables distance filtering. Use world units measured from the model's bounding box.</summary>
	public void EnableDistanceCulling(float showDistance = 50f, float hideDistance = 80f)
	{
		DistanceCullingPolicy.Validate(showDistance, hideDistance);
		ShowDistance = showDistance;
		HideDistance = hideDistance;
		DistanceCullingEnabled = true;
		UpdateVisibility();
	}

	/// <summary>Disables only the distance filter; the explicit player allowlist still applies.</summary>
	public void DisableDistanceCulling()
	{
		DistanceCullingEnabled = false;
		UpdateVisibility();
	}

	private void InitializeVisibility()
	{
		ActiveSchematics.Add(this);
		_visibilityIdentities = GetComponentsInChildren<NetworkIdentity>(true);
		_boundsTransforms = GetComponentsInChildren<Transform>(true)
			.Where(t => t != transform && (!t.TryGetComponent(out PrimitiveObjectToy primitive) || primitive.NetworkPrimitiveFlags != PrimitiveFlags.None)).ToArray();
		_boundsColliders = GetComponentsInChildren<Collider>(true);
		_boundsRenderers = GetComponentsInChildren<Renderer>(true);
		_visibilityInitialized = true;
		UpdateVisibility();
		// Spread models created in the same frame across subsequent visibility ticks.
		_nextVisibilityCheck = Time.unscaledTime + UnityEngine.Random.Range(0.05f, 0.4f);
	}

	internal bool ShouldObserve(NetworkConnectionToClient connection) =>
		_visibilityInitialized && !_destroying && connection != null && connection.isReady &&
		_desiredObservers.Contains(connection) && Allows(connection);

	internal HashSet<NetworkConnectionToClient> DesiredObservers => _desiredObservers;

	private void UpdateVisibility()
	{
		if (!_visibilityInitialized || _destroying)
			return;
		_nextVisibilityCheck = Time.unscaledTime + 0.4f;
		Bounds bounds = DistanceCullingEnabled ? GetVisibilityBounds() : default;
		_nextObservers.Clear();
		foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
			ConsiderObserver(connection, bounds);
		if (NetworkServer.localConnection != null)
			ConsiderObserver(NetworkServer.localConnection, bounds);

		if (_desiredObservers.SetEquals(_nextObservers))
			return;
		foreach (NetworkConnectionToClient connection in _desiredObservers)
		{
			if (!_nextObservers.Contains(connection))
				VisibilityHides++;
		}
		foreach (NetworkConnectionToClient connection in _nextObservers)
		{
			if (!_desiredObservers.Contains(connection))
				VisibilityShows++;
		}
		(_desiredObservers, _nextObservers) = (_nextObservers, _desiredObservers);
		_nextObservers.Clear();

		// Children must disappear before their network parents; show in the reverse order.
		for (int i = _visibilityIdentities.Length - 1; i >= 0; i--)
			SchematicRebuildObserversPatch.Refresh(_visibilityIdentities[i], this, add: false);
		foreach (NetworkIdentity identity in _visibilityIdentities)
			SchematicRebuildObserversPatch.Refresh(identity, this, remove: false);
	}

	private void ConsiderObserver(NetworkConnectionToClient connection, Bounds bounds)
	{
		if (connection == null || !connection.isReady)
			return;
		bool distanceCheck = false;
		float squaredDistance = 0f;
		if (DistanceCullingEnabled)
		{
			Player? player = Player.Get(connection.identity);
			if (player == null || !player.IsOnline)
				return;
			Player viewer = player.CurrentlySpectating ?? player;
			// Non-FPC roles report Vector3.zero as Position. Keep their allowed
			// models until a reliable viewing origin is available (e.g. SCP-079).
			distanceCheck = viewer.RoleBase is IFpcRole;
			if (distanceCheck)
				squaredDistance = bounds.SqrDistance(viewer.Position);
		}
		if (DistanceCullingPolicy.ShouldObserve(Allows(connection), distanceCheck, squaredDistance,
			_desiredObservers.Contains(connection), ShowDistance, HideDistance))
			_nextObservers.Add(connection);
	}

	internal static readonly HashSet<SchematicObject> ActiveSchematics = [];

	private Bounds GetVisibilityBounds()
	{
		Bounds bounds = default;
		bool hasBounds = false;
		foreach (Transform block in _boundsTransforms)
		{
			if (block == null)
				continue;
			// Conservative unit geometry fallback for server-side toys without renderers.
			Matrix4x4 matrix = block.localToWorldMatrix;
			Vector3 x = matrix.MultiplyVector(Vector3.right);
			Vector3 y = matrix.MultiplyVector(Vector3.up);
			Vector3 z = matrix.MultiplyVector(Vector3.forward);
			Vector3 size = new(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
				Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
			IncludeBounds(ref bounds, ref hasBounds, new Bounds(block.position, size));
		}
		foreach (Collider collider in _boundsColliders)
		{
			if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy)
				IncludeBounds(ref bounds, ref hasBounds, collider.bounds);
		}
		foreach (Renderer renderer in _boundsRenderers)
		{
			if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
				IncludeBounds(ref bounds, ref hasBounds, renderer.bounds);
		}
		return hasBounds ? bounds : new Bounds(transform.position, Vector3.zero);
	}

	private static void IncludeBounds(ref Bounds bounds, ref bool hasBounds, Bounds value)
	{
		if (hasBounds)
			bounds.Encapsulate(value);
		else
		{
			bounds = value;
			hasBounds = true;
		}
	}

	private bool _visibilityInitialized;
	private float _nextVisibilityCheck;
	private HashSet<NetworkConnectionToClient> _desiredObservers = [];
	private HashSet<NetworkConnectionToClient> _nextObservers = [];
	private NetworkIdentity[] _visibilityIdentities = [];
	private Transform[] _boundsTransforms = [];
	private Collider[] _boundsColliders = [];
	private Renderer[] _boundsRenderers = [];
}
