internal static class L10n
{
	internal static string T(string cn, string en)
	{
#if CJK_ZH
		return cn;
#else
		return en;
#endif
	}
}
