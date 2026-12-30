namespace NightPlanner.Planning.Configuration;

/// <summary>Chooses the most valuable configuration of a site by solving the assignment problem.</summary>
public static class ExactConfiguration
{
    /// <summary>Builds the matrix of values with a row per instrument and a column per telescope port.</summary>
    /// <param name="pairs">Compatible pairs of a telescope and an instrument with their values.</param>
    /// <param name="instrumentIds">Instrument of each row.</param>
    /// <param name="portTelescopes">Telescope of each port.</param>
    /// <param name="columns">Number of columns in the matrix.</param>
    /// <returns>The matrix of values.</returns>
    private static long[,] ValuesOf(IReadOnlyList<ConfigurationPair> pairs, List<int> instrumentIds, List<int> portTelescopes, int columns)
    {
        //An incompatible pair and a spare column are worth nothing, the same as leaving the instrument out. Such pairs are dropped at the end.
        Dictionary<int, int> rows = instrumentIds.Index().ToDictionary(i => i.Item, i => i.Index);
        ILookup<int, int> ports = portTelescopes.Index().ToLookup(p => p.Item, p => p.Index);
        long[,] values = new long[instrumentIds.Count, columns];
        foreach(ConfigurationPair pair in pairs)
        {
            foreach(int port in ports[pair.TelescopeId])
            {
                values[rows[pair.InstrumentId], port] = pair.ScoreMinutes;
            }
        }
        return values;
    }

    /// <summary>Returns the column chosen for each row so that the total value is the largest possible.</summary>
    /// <param name="values">Value of each pair of a row and a column.</param>
    /// <returns>The column chosen for each row so that the total value is the largest possible.</returns>
    private static int[] Assign(long[,] values)
    {
        //The Hungarian algorithm with potentials for a matrix that has at least as many columns as rows. Row and column 0 are service ones.
        int rows = values.GetLength(0);
        int columns = values.GetLength(1);
        long[] rowPotentials = new long[rows + 1];
        long[] columnPotentials = new long[columns + 1];
        int[] rowOfColumn = new int[columns + 1];
        int[] previous = new int[columns + 1];
        for(int row = 1; row <= rows; row++)
        {
            Release(FindFreeColumn(row));
        }
        int[] columnOfRow = new int[rows];
        for(int column = 1; column <= columns; column++)
        {
            if(rowOfColumn[column] != 0)
            {
                columnOfRow[rowOfColumn[column] - 1] = column - 1;
            }
        }
        return columnOfRow;

        int FindFreeColumn(int row)
        {
            rowOfColumn[0] = row;
            int current = 0;
            long[] slack = new long[columns + 1];
            Array.Fill(slack, long.MaxValue);
            bool[] visited = new bool[columns + 1];
            while(rowOfColumn[current] != 0)
            {
                visited[current] = true;
                int next = Relax(current, slack, visited);
                Shift(slack[next], slack, visited);
                current = next;
            }
            return current;
        }

        int Relax(int current, long[] slack, bool[] visited)
        {
            int row = rowOfColumn[current];
            int nearest = 0;
            for(int column = 1; column <= columns; column++)
            {
                if(visited[column])
                {
                    continue;
                }
                long reduced = -values[row - 1, column - 1] - rowPotentials[row] - columnPotentials[column];
                if(reduced < slack[column])
                {
                    slack[column] = reduced;
                    previous[column] = current;
                }
                if(IsNearer(slack, column, nearest))
                {
                    nearest = column;
                }
            }
            return nearest;
        }

        void Shift(long delta, long[] slack, bool[] visited)
        {
            for(int column = 0; column <= columns; column++)
            {
                if(visited[column])
                {
                    rowPotentials[rowOfColumn[column]] += delta;
                    columnPotentials[column] -= delta;
                }
                else if(column > 0)
                {
                    slack[column] -= delta;
                }
            }
        }

        void Release(int column)
        {
            while(column != 0)
            {
                rowOfColumn[column] = rowOfColumn[previous[column]];
                column = previous[column];
            }
        }

        static bool IsNearer(long[] slack, int column, int nearest)
        {
            return nearest == 0 || slack[column] < slack[nearest];
        }
    }

    /// <summary>Returns the installations with the largest total value that fit into the ports.</summary>
    /// <param name="telescopes">Telescopes with the number of their ports.</param>
    /// <param name="pairs">Compatible pairs of a telescope and an instrument with their values.</param>
    /// <returns>The installations with the largest total value that fit into the ports.</returns>
    public static IReadOnlyList<ConfigurationPair> Choose(IReadOnlyList<TelescopePorts> telescopes, IReadOnlyList<ConfigurationPair> pairs)
    {
        //A telescope with several ports is several columns. The ids are sorted, so the choice does not depend on the order of the input.
        List<int> instrumentIds = pairs.Select(p => p.InstrumentId).Distinct().Order().ToList();
        List<int> portTelescopes = telescopes.OrderBy(t => t.TelescopeId).SelectMany(t => Enumerable.Repeat(t.TelescopeId, t.Ports)).ToList();
        int columns = Math.Max(instrumentIds.Count, portTelescopes.Count);
        int[] chosen = Assign(ValuesOf(pairs, instrumentIds, portTelescopes, columns));
        Dictionary<(int TelescopeId, int InstrumentId), ConfigurationPair> known = pairs.ToDictionary(p => (p.TelescopeId, p.InstrumentId));

        List<ConfigurationPair> installed = [];
        for(int row = 0; row < chosen.Length; row++)
        {
            if(FindPair(row) is { ScoreMinutes: > 0 } pair)
            {
                installed.Add(pair);
            }
        }
        return installed.OrderBy(p => p.TelescopeId).ThenBy(p => p.InstrumentId).ToList();

        ConfigurationPair? FindPair(int row)
        {
            int port = chosen[row];
            return port < portTelescopes.Count ? known.GetValueOrDefault((portTelescopes[port], instrumentIds[row])) : null;
        }
    }
}