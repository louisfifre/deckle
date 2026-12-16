namespace Deckle.Projects;

public static class UncommittedFiles
{
    public static int Count(string porcelainZ)
    {
        int count = 0;
        string[] fields = porcelainZ.Split('\0');
        for (int i = 0; i < fields.Length; i++)
        {
            string field = fields[i];
            if (field.Length < 4) continue;
            count++;
            if (field[0] is 'R' or 'C' || field[1] is 'R' or 'C') i++;
        }
        return count;
    }
}
