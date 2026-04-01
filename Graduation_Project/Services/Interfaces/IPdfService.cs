using Graduation_Project.ViewModels.Cv;

namespace Graduation_Project.Services.Interfaces
{
    public interface IPdfService
    {
        byte[] GenerateCvPdf(CvViewModel model);
    }
}