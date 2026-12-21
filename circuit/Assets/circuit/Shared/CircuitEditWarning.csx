using Sandbox.UI;

/// <summary>Prefer recipient phrases. Only the host supplies an alternate warning for this receipt.</summary>
public static class CircuitEditWarning
{
	static string Key(int kind)
	{
		if(kind==0)return "#circuit.refuse.confirm_change";
		if(kind==1)return "#circuit.refuse.confirm_pair";
		if(kind==2)return "#circuit.refuse.confirm_weld";
		return null;
	}

	static bool Valid(string value)
	{
		if(string.IsNullOrEmpty(value) || value.Length>240 || value.Contains("#") ||
		   value.Contains("<") || value.Contains(">") || value.Contains("circuit."))return false;
		var slot=value.IndexOf("{count}",StringComparison.Ordinal);
		if(slot<0 || slot!=value.LastIndexOf("{count}",StringComparison.Ordinal))return false;
		var rest=value.Replace("{count}","");
		if(rest.Trim().Length==0 || rest.Contains("{") || rest.Contains("}"))return false;
		foreach(var c in value)if(char.IsControl(c))return false;
		return true;
	}

	public static string Template(string rows)
	{
		var key=Key(CircuitEditPreview.PairKind(rows));
		if(key is null)return "";
		Panel holder=null;
		try
		{
			holder=new Panel();
			var label=holder.AddChild<Label>();
			label.Text=key;
			var result=label.Text;
			return Valid(result)?result:"";
		}
		catch(Exception){return "";}
		finally{if(holder!=null)holder.Delete(true);}
	}

	public static string Resolve(string rows,string local,string fallback)
	{
		var count=CircuitEditPreview.RowCount(rows);
		if(count<0)return null;
		var pattern=Valid(local)?local:Valid(fallback)?fallback:null;
		return pattern is null?null:pattern.Replace("{count}",count.ToString());
	}

	public static bool Show(string rows,string fallback)
	{
		try
		{
			var line=Resolve(rows,Template(rows),fallback);
			if(line is null || Notices.Current==null || Notices.Current.Panel==null)return false;
			return Notices.AddNotice("block",CircuitLook.Invalid,line,3f)!=null;
		}
		catch(Exception){return false;}
	}
}
