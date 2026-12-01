namespace GazeProbe
{
    // The wording of the C++ build's labels_ja.cpp, unchanged.
    internal static class LabelsJa
    {
        private static readonly string[] LABELS = { "明暗", "色の対比", "彩度", "顔", "中央寄り" };

        private static readonly string[] HINTS =
        {
            "周囲と比べて明度がどれだけ変化しているか。輪郭や描き込みの密な所ほど強くなります。",
            "周囲の平均的な色から、色相や彩度がどれだけ離れているか。",
            "色そのものの鮮やかさ。周囲に関係なく、鮮やかな色ほど強くなります。",
            "検出した顔の位置。人は絵の中の顔をまず見ます。",
            "画面の中央ほど強くなります。人は画面の中央から見始める傾向があります。",
        };

        public static string Label(Channel c)
        {
            return LABELS[(int)c];
        }

        public static string Hint(Channel c)
        {
            return HINTS[(int)c];
        }
    }
}
