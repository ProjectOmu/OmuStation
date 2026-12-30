using Content.Server.Shuttles.Components;
using Robust.Shared.Map.Components;
using Content.Shared.Atmos;
using Content.Shared.NodeContainer;

namespace Content.Server.NodeContainer.Nodes;


[DataDefinition, Virtual]
public partial class DockablePipeNode : PipeNode
{

    public override IEnumerable<Node> GetReachableNodes(Entity<TransformComponent> xform, // Omu - Wizden compatibility
        EntityQuery<NodeContainerComponent> nodeQuery,
        EntityQuery<TransformComponent> xformQuery,
        Entity<MapGridComponent>? grid, // Omu - Wizden compatibility
        IEntityManager entMan)
    {
        foreach (var pipe in base.GetReachableNodes((xform.Owner, xform), nodeQuery, xformQuery, grid, entMan)) // Omu - Wizden compatibility
        {
            yield return pipe;
        }

        if (!xform.Comp.Anchored || grid == null) // Omu - Wizden compatibility
            yield break;

        if (entMan.TryGetComponent(Owner, out DockingComponent? docking)
            && docking.DockedWith != null
            && nodeQuery.TryComp(docking.DockedWith, out var otherNode))
        {
            // Hack: this doesn't take into account the direction of the dockable port.
            foreach (var node in otherNode.Nodes.Values)
            {
                if (node is DockablePipeNode pipe)
                    yield return pipe;
            }
        }
    }
}
