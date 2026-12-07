namespace OutputWriter;

public interface ICsvRecord
{
    static abstract string Header { get; }
    string ToCsvRow();
}

public class CsvWriter<T>(string file_path) where T : ICsvRecord
{
    private readonly string _file_path = file_path;
    private bool header;

    /// <summary>
    /// Write a row into the file
    /// On first call, it will first write the header
    /// </summary>
    /// <param name="record_data">data object containing the values to be written</param>
    public void WriteRecord(T record_data)
    {
        if (!header)
        {
            WriteHeader();
        }
        File.AppendAllText(_file_path, Environment.NewLine + record_data.ToCsvRow());
    }
    
    private void WriteHeader()
    {
        header = true;
        File.WriteAllText(_file_path, T.Header);
    }
}