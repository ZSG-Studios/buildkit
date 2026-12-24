using Sandbox.UI;

/// <summary>What one element of a panel does, as data: see <see cref="CircuitClickPanel"/>.</summary>
public sealed class CircuitClick
{
	public Panel On { get; set; }
	public string Event { get; set; } = "onclick";
	/// <summary>The event goes no further than this element.</summary>
	public bool Stop { get; set; }
	public string Act { get; set; }
	public int Index { get; set; }
	public string Name { get; set; }
	public string Value { get; set; }
	public CircuitCatalogEntry Entry { get; set; }
	public CircuitMultiGate Gate { get; set; }
	public Panel Other { get; set; }
	public IconPanel Icon { get; set; }
}

/// <summary>
/// A panel whose elements' events bubble up to it, where it looks up what they do. A script reload drops any
/// callback the engine holds, but keeps these objects and runs their new code, so none is handed over.
/// </summary>
public class CircuitClickPanel : Panel
{
	readonly List<CircuitClick> clicks = new();

	public void On( Panel on, CircuitClick click )
	{
		clicks.RemoveAll( x => !x.On.IsValid() );
		click.On = on;
		clicks.Add( click );
	}

	protected virtual void Run( CircuitClick click ) { }

	protected override void OnEvent( PanelEvent e )
	{
		var stopped = false;
		for ( var at = e.Target; !stopped && at is not null; at = at.Parent )
		{
			foreach ( var click in clicks.Where( x => x.On == at && e.Is( x.Event ) ).ToList() )
			{
				if ( click.Stop ) { stopped = true; e.StopPropagation(); }
				Run( click );
			}
			if ( at == this ) break;
		}
		base.OnEvent( e );
	}
}
