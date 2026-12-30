import { useEffect, useState } from 'react';
import { PhotoPicker, toProblem, useAuth } from 'tailorspadi-shared';

export const employmentTypes = ['Full-time', 'Part-time', 'Contract', 'Apprentice'];

export type Offer = { employmentType: string; roles: string[]; expiresAtUtc: string };
export type Profile = {
  staffId: string; id: string; name: string; email: string; roles: string[]; employmentType: string;
  offer?: Offer; trainingStatus?: string;
  joinedAtUtc: string; status: string; endedAtUtc?: string; workPhone?: string; skills?: string;
  emergencyContact?: string; internalNotes?: string; business: string; logo?: string;
};

export function ProfileFields({ member, personal, busy, save }: {
  member: Profile; personal?: boolean; busy: boolean; save: (data: object) => void;
}) {
  const { api } = useAuth();
  const path = (personal ? '/staff/membership/' : '/backoffice/staff/') + member.id + '/photo';
  const [preview, setPreview] = useState('');
  const [error, setError] = useState('');
  const [file, setFile] = useState<File>();
  const [uploading, setUploading] = useState(false);
  useEffect(() => () => { if (preview) URL.revokeObjectURL(preview); }, [preview]);
  async function photo(file?: File, remove = false) {
    setError('');
    setUploading(true);
    try {
      if (remove) {
        await api.delete(path);
        setPreview('');
        setFile(undefined);
        return;
      }
      if (file) {
        const data = new FormData();
        data.append('file', file);
        await api.post(path, data, { headers: { 'Content-Type': undefined } });
      }
      setFile(undefined);
      const result = await api.get<Blob>(path, { responseType: 'blob' });
      if (result.status === 204) setError('No staff photograph yet.');
      else setPreview(URL.createObjectURL(result.data));
    } catch (caught) {
      setError(toProblem(caught).title);
    } finally {
      setUploading(false);
    }
  }
  return <><div className="d-grid gap-2 mb-3">
    {preview && <img src={preview} width="96" alt={member.name} />}
    <button className="btn btn-outline-success" disabled={uploading} onClick={() => void photo()}>View staff photo</button>
    <PhotoPicker key={preview} label="Upload staff photo" select={setFile} />
    {file && <button type="button" className="btn btn-success" disabled={uploading} onClick={() => void photo(file)}>Save staff photo</button>}
    {preview && <button type="button" className="btn btn-outline-danger" disabled={uploading} onClick={() => void photo(undefined, true)}>Remove staff photo</button>}
    {error && <p role="status">{error}</p>}
  </div>
  <form className="d-grid gap-2" onSubmit={event => {
    event.preventDefault();
    save(Object.fromEntries(new FormData(event.currentTarget)));
  }}>
    <label>Work phone<input className="form-control" type="tel" name="workPhone" required maxLength={32} defaultValue={member.workPhone} /></label>
    <label>Skills<input className="form-control" name="skills" maxLength={160} defaultValue={member.skills} /></label>
    {personal ? <label>Emergency contact<input className="form-control" name="emergencyContact" maxLength={160} defaultValue={member.emergencyContact} /></label> : <>
      {member.employmentType !== 'Apprentice' && <label>Employment type
        <select className="form-select" name="employmentType" defaultValue={member.employmentType}>
          {employmentTypes.slice(0, 3).map(value => <option key={value}>{value}</option>)}
        </select></label>}
      {member.emergencyContact != null && <p>Emergency contact · {member.emergencyContact || 'Not provided'}</p>}
      {member.internalNotes != null && <label>Internal notes<textarea className="form-control" name="internalNotes" maxLength={500} defaultValue={member.internalNotes} /></label>}
    </>}
    <button className="btn btn-success" disabled={busy}>Save profile</button>
  </form></>;
}
