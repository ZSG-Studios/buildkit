// For Test-CameraScreens.ps1, in the joined game: a number that changes when a feed camera draws something else.
long sum = 17;
foreach ( var lens in Game.ActiveScene.GetAllObjects( false ).Where( x => x.IsValid() && x.Name == "circuit_feed_lens" ) )
{
	var pixels = lens.GetComponent<CameraComponent>( true )?.RenderTarget?.GetPixels();
	if ( pixels is null ) continue;
	for ( var i = 0; i < pixels.Length; i += 97 ) sum = unchecked( sum * 31 + pixels[i].r + pixels[i].g * 3 + pixels[i].b * 7 );
}
return $"{sum}";
