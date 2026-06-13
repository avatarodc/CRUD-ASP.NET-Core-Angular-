import { Component, OnInit, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { CommonModule } from '@angular/common';
import { UserService } from '../../core/services/user.service';
import { User, PagedResult } from '../../shared/models/user.model';

@Component({
  selector: 'app-users',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, FormsModule],
  templateUrl: './users.component.html',
  styleUrl: './users.component.css'
})
export class UsersComponent implements OnInit {
  result    = signal<PagedResult<User> | null>(null);
  loading   = signal(true);
  error     = signal('');
  success   = signal('');
  showModal = signal(false);
  editUser  = signal<User | null>(null);
  saving    = signal(false);

  search = ''; role = ''; page = 1;

  form = this.fb.group({
    firstName: ['', [Validators.required, Validators.minLength(2)]],
    lastName:  ['', [Validators.required, Validators.minLength(2)]],
    email:     ['', [Validators.required, Validators.email]],
    password:  ['', [Validators.required, Validators.minLength(6)]],
    role:      ['User', Validators.required]
  });

  constructor(private userService: UserService, private fb: FormBuilder) {}

  ngOnInit() { this.load(); }

  load() {
    this.loading.set(true);
    this.userService.getAll(this.page, 10, this.search, this.role).subscribe({
      next:  (r: PagedResult<User>) => { this.result.set(r); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }

  openCreate() {
    this.editUser.set(null);
    this.form.reset({ role: 'User' });
    this.form.get('email')!.enable();
    this.form.get('password')!.enable();
    this.showModal.set(true);
  }

  openEdit(user: User) {
    this.editUser.set(user);
    this.form.patchValue({ firstName: user.firstName, lastName: user.lastName, role: user.role });
    this.form.get('email')!.disable();
    this.form.get('password')!.disable();
    this.showModal.set(true);
  }

  closeModal() { this.showModal.set(false); }

  onSubmit() {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.saving.set(true);
    this.error.set('');

    const v = this.form.getRawValue();

    const obs = this.editUser()
      ? this.userService.update(this.editUser()!.id, { firstName: v.firstName!, lastName: v.lastName!, role: v.role! })
      : this.userService.create({ firstName: v.firstName!, lastName: v.lastName!, email: v.email!, password: v.password!, role: v.role! });

    obs.subscribe({
      next: () => {
        this.saving.set(false);
        this.showModal.set(false);
        this.success.set(this.editUser() ? 'Utilisateur modifié' : 'Utilisateur créé');
        this.load();
        setTimeout(() => this.success.set(''), 3000);
      },
      error: (err: any) => {
        this.saving.set(false);
        this.error.set(err.error?.message ?? 'Une erreur est survenue');
      }
    });
  }

  toggleActive(user: User) {
    this.userService.toggleActive(user.id).subscribe({ next: () => this.load() });
  }

  deleteUser(user: User) {
    if (!confirm(`Supprimer ${user.firstName} ${user.lastName} ?`)) return;
    this.userService.delete(user.id).subscribe({
      next: () => { this.success.set('Utilisateur supprimé'); this.load(); setTimeout(() => this.success.set(''), 3000); },
      error: (err: any) => this.error.set(err.error?.message ?? 'Erreur suppression')
    });
  }

  onSearch(e: Event) {
    this.search = (e.target as HTMLInputElement).value;
    this.page = 1; this.load();
  }

  goToPage(p: number) { this.page = p; this.load(); }

  isInvalid(field: string): boolean {
    const ctrl = this.form.get(field);
    return !!(ctrl?.invalid && ctrl?.touched);
  }

  get pages(): number[] {
    const total = this.result()?.totalPages ?? 0;
    return Array.from({ length: total }, (_, i) => i + 1);
  }
}
