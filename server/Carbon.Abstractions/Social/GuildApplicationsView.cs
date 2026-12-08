// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social;

/// <summary>Pending guild join applications projected for officers and the leader (ADR-066).</summary>
/// <param name="ApplicantNames">Applicant character names.</param>
/// <param name="ApplicantLevels">Applicant levels.</param>
/// <param name="ApplicantClassIds">Applicant class ids.</param>
/// <param name="ApplicantOnline"><c>1</c> when online, else <c>0</c>.</param>
/// <param name="AppliedUnixSeconds">Submission timestamp in Unix seconds.</param>
public sealed record GuildApplicationsView(
    string[] ApplicantNames,
    ushort[] ApplicantLevels,
    byte[] ApplicantClassIds,
    byte[] ApplicantOnline,
    long[] AppliedUnixSeconds);
