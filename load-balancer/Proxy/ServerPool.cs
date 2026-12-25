namespace RetailBalancer;

public sealed record ServerStatus(Backend Server, bool Healthy, bool Enabled, int Active, long Total, double? LatencyMs);

internal sealed class Node(Backend server)
{
    public Backend Server { get; } = server;
    public bool Healthy;
    public bool Enabled = true;
    public int Active;
    public long Total;
    public double? LatencyMs;
}

internal sealed class ServerPool(Options options)
{
    private readonly Lock _gate = new();
    private int _next;
    private Algorithm _algorithm = options.Algorithm;
    public Node[] Nodes { get; } = options.Servers.Select(s => new Node(s)).ToArray();

    public ServerStatus[] Snapshot()
    {
        lock (_gate)
            return Nodes.Select(n => new ServerStatus(n.Server, n.Healthy, n.Enabled, n.Active, n.Total, n.LatencyMs)).ToArray();
    }

    public void SetAlgorithm(Algorithm algorithm)
    {
        lock (_gate) _algorithm = algorithm;
    }

    public void SetEnabled(int index, bool enabled)
    {
        lock (_gate) Nodes[index].Enabled = enabled;
    }

    public bool SetHealth(Node node, bool healthy, double? latency)
    {
        lock (_gate)
        {
            node.LatencyMs = healthy ? latency : null;
            if (node.Healthy == healthy) return false;
            node.Healthy = healthy;
            return true;
        }
    }

    // Reserve before connecting. New clients must see pending attempts in the count.
    public Node? Reserve(HashSet<Node> attempted)
    {
        lock (_gate)
        {
            int best = -1;
            for (var offset = 0; offset < Nodes.Length; offset++)
            {
                var i = (_next + offset) % Nodes.Length;
                var n = Nodes[i];
                if (!n.Enabled || !n.Healthy || n.Active >= n.Server.MaxConnections || attempted.Contains(n))
                    continue;
                if (best < 0 || n.Active < Nodes[best].Active) best = i;
                if (_algorithm == Algorithm.RoundRobin) break;
            }
            if (best < 0) return null;
            _next = (best + 1) % Nodes.Length;
            Nodes[best].Active++;
            return Nodes[best];
        }
    }

    public void Connected(Node node)
    {
        lock (_gate) node.Total++;
    }

    public void Release(Node node)
    {
        lock (_gate) node.Active--;
    }
}
