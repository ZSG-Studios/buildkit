// Body for sbox-cli run_csharp, used by tools/Harness.ps1 right after play_start.
// "hold" keeps changed files back until Play stops, with the engine's own FileWatch.Suppress: it defers them, so
// they load afterwards and none is lost. "live" only marks Play as started by the tools. "state" reads the mark.
var key = "buildkit.play";
var domain = AppDomain.CurrentDomain;
var command = "__COMMAND__";
if ( command != "state" && Game.IsPlaying && domain.GetData( key ) is null )
{
	IDisposable hold = null;
	if ( command == "hold" )
	{
		var suppress = typeof( Sandbox.FileWatch ).GetMethod( "Suppress", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic );
		if ( suppress is null ) throw new Exception( "The engine no longer has FileWatch.Suppress; update tools/PlayHold.cs." );
		hold = (IDisposable)suppress.Invoke( null, null );
	}
	domain.SetData( key, command );
	// Whoever stops Play, a person or a tool, the files are let go.
	async Task Release()
	{
		try { while ( Game.IsPlaying ) await Task.Delay( 200 ); }
		finally { domain.SetData( key, null ); hold?.Dispose(); }
	}
	_ = Release();
}
return new { ours = Game.IsPlaying && domain.GetData( key ) is not null, mode = domain.GetData( key ) as string };
