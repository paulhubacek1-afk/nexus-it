namespace NexusIT.Game
{
    /// <summary>
    /// A deliberately rough outline of Europe (longitude, latitude pairs) for the dot-matrix wall map.
    /// Hand-made from approximate coastline points; good enough to recognise the continent, not for navigation.
    /// </summary>
    public static class EuropeOutline
    {
        static readonly float[][] Polygons =
        {
            // Mainland: Portugal → Bay of Biscay → North Sea → Denmark → Baltic → east edge → Black Sea → Greece → Adriatic → Italy → Riviera → Spain
            new float[]
            {
                -8.9f,37.0f, -9.5f,38.8f, -8.9f,41.0f, -8.9f,42.5f, -9.3f,43.1f, -8.0f,43.7f, -5.8f,43.6f, -4.0f,43.4f, -1.8f,43.4f,
                -1.2f,44.7f, -1.3f,46.2f, -2.2f,47.1f, -3.0f,47.6f, -4.6f,48.0f, -4.7f,48.6f, -3.0f,48.8f, -1.6f,48.7f, -1.9f,49.7f,
                -1.2f,49.4f, 0.2f,49.5f, 1.0f,50.0f, 1.6f,50.9f, 2.5f,51.1f, 3.3f,51.4f, 4.0f,51.9f, 4.6f,52.9f, 5.0f,53.4f, 6.9f,53.5f,
                8.0f,53.6f, 8.6f,53.9f, 8.9f,54.8f, 8.6f,55.4f, 8.1f,56.6f, 8.6f,57.1f, 10.5f,57.7f, 10.5f,57.2f, 10.3f,56.6f, 10.9f,56.4f,
                10.2f,55.6f, 9.8f,55.0f, 10.9f,54.4f, 11.2f,54.0f, 12.5f,54.5f, 13.6f,54.4f, 14.3f,53.9f, 16.0f,54.3f, 17.8f,54.8f,
                18.6f,54.4f, 19.6f,54.4f, 21.1f,55.2f, 21.0f,56.4f, 21.5f,57.3f, 22.6f,57.7f, 23.5f,57.0f, 24.3f,57.3f, 24.3f,58.3f,
                23.5f,58.6f, 23.4f,59.3f, 25.5f,59.6f, 28.0f,59.5f, 30.0f,59.9f, 32.0f,60.0f, 32.0f,46.6f, 30.5f,46.3f, 30.0f,45.2f,
                29.6f,44.7f, 28.6f,44.0f, 28.0f,42.5f, 28.9f,41.0f, 27.5f,40.9f, 26.3f,40.6f, 26.0f,40.8f, 24.5f,40.9f, 23.9f,40.4f,
                23.3f,39.9f, 22.6f,40.3f, 22.9f,39.3f, 23.2f,38.9f, 24.0f,38.2f, 23.0f,37.9f, 22.8f,37.3f, 23.2f,36.5f, 22.5f,36.4f,
                21.7f,36.8f, 21.1f,37.8f, 21.4f,38.4f, 20.7f,38.8f, 20.2f,39.5f, 19.4f,40.4f, 19.5f,41.8f, 18.5f,42.5f, 17.0f,43.2f,
                15.9f,43.6f, 15.2f,44.3f, 14.4f,45.2f, 13.6f,45.1f, 13.7f,45.7f, 12.4f,45.5f, 12.3f,44.9f, 12.4f,44.2f, 13.6f,43.5f,
                14.4f,42.4f, 15.2f,41.9f, 16.2f,41.8f, 17.2f,40.9f, 18.5f,40.1f, 18.0f,39.9f, 17.1f,40.5f, 16.5f,39.7f, 17.2f,39.0f,
                16.6f,38.4f, 16.1f,37.9f, 15.6f,38.0f, 15.8f,38.9f, 15.6f,40.1f, 14.9f,40.3f, 14.0f,40.8f, 12.6f,41.5f, 11.1f,42.4f,
                10.5f,43.0f, 10.2f,43.9f, 9.2f,44.4f, 8.0f,43.9f, 7.4f,43.7f, 6.2f,43.1f, 4.6f,43.4f, 3.2f,43.0f, 3.1f,42.4f, 3.2f,41.9f,
                2.1f,41.3f, 0.9f,41.0f, 0.0f,39.9f, -0.3f,39.4f, 0.2f,38.8f, -0.5f,38.3f, -0.8f,37.6f, -1.6f,37.0f, -2.2f,36.7f,
                -4.4f,36.7f, -5.3f,36.1f, -6.0f,36.3f, -6.4f,36.8f, -7.4f,37.2f, -8.0f,37.0f,
            },
            // Scandinavia and Finland
            new float[]
            {
                5.6f,58.6f, 5.2f,59.3f, 4.9f,60.4f, 5.0f,61.6f, 5.3f,62.4f, 7.0f,63.0f, 8.5f,63.6f, 10.5f,64.5f, 12.5f,66.0f, 14.5f,67.8f,
                16.0f,68.6f, 19.0f,69.8f, 23.0f,70.6f, 28.0f,71.0f, 32.0f,70.0f, 32.0f,61.0f, 29.0f,60.6f, 26.5f,60.4f, 24.5f,60.0f,
                22.9f,59.9f, 21.4f,60.6f, 21.4f,61.9f, 21.5f,63.2f, 23.0f,63.9f, 24.6f,64.9f, 25.4f,65.4f, 24.6f,65.8f, 23.0f,65.8f,
                22.0f,65.5f, 21.3f,64.8f, 20.3f,63.8f, 18.9f,63.3f, 17.6f,62.4f, 17.3f,61.5f, 17.2f,60.7f, 18.6f,60.2f, 18.9f,59.7f,
                18.0f,59.0f, 16.8f,58.4f, 16.6f,57.4f, 16.4f,56.6f, 15.7f,56.2f, 14.4f,55.6f, 12.9f,55.4f, 12.8f,56.0f, 12.2f,56.9f,
                11.7f,57.7f, 11.1f,58.9f, 10.6f,59.4f, 10.3f,59.0f, 9.6f,59.0f, 8.2f,58.1f, 7.0f,58.0f,
            },
            // Great Britain
            new float[]
            {
                -5.7f,50.1f, -4.2f,50.4f, -3.0f,50.7f, -1.0f,50.8f, 1.3f,51.1f, 1.4f,51.4f, 0.6f,51.6f, 1.7f,52.6f, 1.7f,52.9f, 0.3f,53.4f,
                -0.2f,54.1f, -0.6f,54.6f, -1.5f,55.4f, -2.0f,56.0f, -2.6f,56.3f, -1.8f,57.5f, -3.3f,57.7f, -4.0f,57.6f, -3.1f,58.6f,
                -5.0f,58.6f, -5.8f,57.8f, -5.6f,56.4f, -5.5f,55.4f, -4.9f,55.0f, -3.4f,54.9f, -3.6f,54.3f, -3.0f,53.8f, -3.1f,53.3f,
                -4.6f,53.3f, -4.1f,52.8f, -4.4f,52.2f, -5.2f,51.8f, -4.2f,51.6f, -3.0f,51.5f, -3.6f,51.2f, -4.5f,51.0f,
            },
            // Ireland
            new float[] { -6.0f,52.2f, -6.2f,53.9f, -5.6f,54.5f, -7.3f,55.3f, -8.5f,54.5f, -10.0f,54.2f, -9.9f,53.4f, -9.0f,53.1f, -10.4f,51.9f, -8.4f,51.6f, -6.4f,52.2f },
            // Zealand
            new float[] { 11.0f,55.4f, 12.6f,55.6f, 12.4f,56.1f, 11.8f,55.9f, 10.9f,55.7f },
            // Anatolia
            new float[] { 26.1f,39.5f, 26.4f,40.2f, 27.5f,40.4f, 29.0f,40.95f, 29.1f,41.2f, 31.0f,41.1f, 32.0f,41.5f, 32.0f,36.2f, 29.0f,36.6f, 27.4f,37.0f, 27.2f,37.9f, 26.3f,38.3f, 26.8f,38.9f },
            // Sardinia, Corsica, Mallorca, Sicily
            new float[] { 8.4f,39.0f, 9.6f,39.1f, 9.8f,40.9f, 9.2f,41.2f, 8.2f,40.9f, 8.4f,40.0f },
            new float[] { 8.6f,41.4f, 9.4f,41.4f, 9.5f,43.0f, 8.6f,42.4f },
            new float[] { 2.4f,39.5f, 3.5f,39.7f, 3.1f,39.95f, 2.4f,39.7f },
            new float[] { 12.4f,37.8f, 13.5f,38.2f, 15.6f,38.3f, 15.1f,37.0f, 12.6f,37.6f },
        };

        /// <summary>Even-odd point-in-polygon test over all outlines.</summary>
        public static bool IsLand(float lon, float lat)
        {
            foreach (var p in Polygons)
            {
                bool inside = false;
                int n = p.Length / 2;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    float xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
                    if ((yi > lat) != (yj > lat) && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi) inside = !inside;
                }
                if (inside) return true;
            }
            return false;
        }
    }
}
