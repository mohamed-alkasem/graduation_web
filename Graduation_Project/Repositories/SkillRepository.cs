using Graduation_Project.Repositories.Interfaces;
using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Repositories.Interfaces;

namespace GraduationProject.Repositories
{
    public class SkillRepository(ApplicationDbContext context)
        : Repository<Skill>(context), ISkillRepository
    {
    }
}