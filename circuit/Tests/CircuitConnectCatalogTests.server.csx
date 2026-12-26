/// <summary>
/// Every output of every catalogue part against every input of every catalogue part, through the
/// host's own wire check. New parts are covered by being in the catalogue.
/// </summary>
public static class CircuitConnectCatalogTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var outputs = new List<CircuitConnectPort>();
			var inputs = new List<CircuitConnectPort>();
			foreach ( var entry in CircuitCatalog.All().Where( x => !x.IsExtension ) )
			{
				var from = rig.Spawn( entry.Id );
				var to = rig.Spawn( entry.Id );
				check.True( from.IsValid() && to.IsValid() && from.Ports.Inputs.Count + from.Ports.Outputs.Count > 0, $"{entry.Id} makes a part with ports" );
				if ( !from.IsValid() || !to.IsValid() ) continue;
				foreach ( var port in from.Ports.Outputs ) outputs.Add( new CircuitConnectPort { Part = from, Port = port } );
				foreach ( var port in to.Ports.Inputs ) inputs.Add( new CircuitConnectPort { Part = to, Port = port } );
			}

			var failures = new List<string>();
			foreach ( var sent in outputs )
			{
				foreach ( var taken in inputs )
				{
					CircuitComponent source = sent.Part, target = taken.Part;
					CircuitPort output = sent.Port, input = taken.Port;
					// Adaptable ports take any first kind and may be joined to each other.
					var refused = output.Auto || input.Auto || output.Any || input.Any ? null
						: CircuitConnectRules.Refused( output.Type, input.Type );
					var reason = CircuitWiring.Check( source, output.Id, target, input.Id );
					var expected = refused is null ? null : CircuitConnectRules.Phrase( output.Type, input.Type );
					if ( reason != expected )
						failures.Add( $"{source.CatalogId}.{output.Id}({output.Type}) > {target.CatalogId}.{input.Id}({input.Type}): {reason ?? "allowed"}, wanted {expected ?? "allowed"}" );
				}
			}

			CircuitConnectRules.Report( check, failures, outputs.Count * inputs.Count, "port pairs" );
			check.True( outputs.Count > 100 && inputs.Count > 100, $"the catalogue was walked: {outputs.Count} outputs, {inputs.Count} inputs" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}

public sealed class CircuitConnectPort
{
	public CircuitComponent Part;
	public CircuitPort Port;
}
